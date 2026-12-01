using System;
using System.IO;
using System.Runtime.InteropServices;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.HandLandmarker;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;

public sealed class BodyHandInput : MonoBehaviour
{
    private const float TrackingTimeout = 0.25f;
    private const int BytesPerPixel = 4;

    [SerializeField] private bool mirrorX = true;
    [SerializeField, Range(15, 60)] private int requestedWebcamFps = 30;
    [SerializeField] private bool logCaptureStats;

    private static readonly Mediapipe.ImageFrame.Deleter ReleasePixels = FreePixels;
    private readonly object resultLock = new object();

    private WebCamTexture webcam;
    private RenderTexture captureTexture;
    private AsyncGPUReadbackRequest readbackRequest;
    private bool readbackPending;
    private bool stopping;
    private long captureTimestamp;

    private static readonly ProfilerMarker CaptureMarker = new ProfilerMarker("BodyHand.CaptureGPU");
    private static readonly ProfilerMarker ReadbackMarker = new ProfilerMarker("BodyHand.ReadbackReady");
    private static readonly ProfilerMarker SubmitMarker = new ProfilerMarker("BodyHand.SubmitAsync");
    private byte[] frameBytes;
    private HandLandmarker landmarker;

    // The callback writes only this result slot. Unity objects stay on the main thread.
    private Vector2 latestTip;
    private bool latestHasHand;
    private long latestResultTimestamp = -1;
    private long lastReadTimestamp = -1;
    private long lastSentTimestamp = -1;

    private Vector2 aim;
    private float lastSeen = float.NegativeInfinity;
    private bool startFailed;

    private double sampleStartedAt;
    private int submittedFrames;
    private int receivedFrames;
    private double totalResultTimeMs;

    public bool TryReadAim(out Vector2 viewportAim)
    {
        viewportAim = aim;
        if (!isActiveAndEnabled || !EnsureStarted())
            return false;

        float now = Time.unscaledTime;
        long nowMs = (long)(Time.realtimeSinceStartupAsDouble * 1000.0);
        ReadLatestResult(now, nowMs);

        bool awaitingResult = lastSentTimestamp > lastReadTimestamp &&
                              nowMs - lastSentTimestamp < TrackingTimeout * 1000f;
        if (!awaitingResult && !readbackPending && webcam.didUpdateThisFrame &&
            webcam.width > 16 && webcam.height > 16)
        {
            try
            {
                BeginFrameReadback(nowMs);
            }
            catch (Exception error)
            {
                StopTracking();
                startFailed = true;
                Debug.LogWarning($"[BodyHand] LIVE_STREAM input failed: {error.Message}", this);
                return false;
            }
        }

        if (logCaptureStats)
            LogCaptureStats();

        if (now - lastSeen > TrackingTimeout)
            return false;

        viewportAim = aim;
        return true;
    }

    private void ReadLatestResult(float now, long nowMs)
    {
        Vector2 tip;
        bool hasHand;
        lock (resultLock)
        {
            if (latestResultTimestamp <= lastReadTimestamp)
                return;

            lastReadTimestamp = latestResultTimestamp;
            tip = latestTip;
            hasHand = latestHasHand;
        }

        receivedFrames++;
        totalResultTimeMs += Math.Max(0L, nowMs - lastReadTimestamp);

        if (!hasHand || nowMs - lastReadTimestamp > TrackingTimeout * 1000f)
            return;

        float x = mirrorX ? 1f - tip.x : tip.x;
        float y = 1f - tip.y;
        aim = new Vector2(Mathf.Clamp01(x), Mathf.Clamp01(y));

        lastSeen = now;
    }

    private void OnHandResult(HandLandmarkerResult result, Mediapipe.Image image, long timestamp)
    {
        bool hasHand = result.handLandmarks != null && result.handLandmarks.Count > 0;
        Vector2 tip = default;
        if (hasHand)
        {
            var indexTip = result.handLandmarks[0].landmarks[8];
            tip = new Vector2(indexTip.x, indexTip.y);
        }

        lock (resultLock)
        {
            if (timestamp <= latestResultTimestamp)
                return;

            latestResultTimestamp = timestamp;
            latestHasHand = hasHand;
            latestTip = tip;
        }
    }

    private void BeginFrameReadback(long nowMs)
    {
        using (CaptureMarker.Auto())
        {
            const int width = 320;
            const int height = 240;
            if (captureTexture == null)
            {
                captureTexture = new RenderTexture(
                    width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                captureTexture.name = "Body Hand Capture";
                captureTexture.Create();
                frameBytes = new byte[width * height * BytesPerPixel];
            }

            RenderTexture previous = RenderTexture.active;
            try
            {
                bool flipVertically = !webcam.videoVerticallyMirrored;
                Vector2 scale = new Vector2(1f, flipVertically ? -1f : 1f);
                Vector2 offset = new Vector2(0f, flipVertically ? 1f : 0f);
                Graphics.Blit(webcam, captureTexture, scale, offset);
            }
            finally
            {
                RenderTexture.active = previous;
            }

            captureTimestamp = Math.Max(lastSentTimestamp + 1, nowMs);
            readbackPending = true;
            try
            {
                readbackRequest = AsyncGPUReadback.Request(
                    captureTexture, 0, TextureFormat.RGBA32, OnFrameReadback);
            }
            catch
            {
                readbackPending = false;
                throw;
            }
        }
    }

    private void OnFrameReadback(AsyncGPUReadbackRequest request)
    {
        readbackPending = false;
        if (stopping || landmarker == null)
            return;

        try
        {
            using (ReadbackMarker.Auto())
            {
                if (request.hasError)
                    throw new InvalidOperationException("GPU webcam readback failed.");

                // Read only completed requests. No GPU wait is performed during gameplay.
                request.GetData<byte>().CopyTo(frameBytes);
                SendFrame(captureTimestamp, captureTexture.width, captureTexture.height);
            }
        }
        catch (Exception error)
        {
            StopTracking();
            startFailed = true;
            Debug.LogWarning($"[BodyHand] Async readback failed: {error.Message}", this);
        }
    }

    private void SendFrame(long timestamp, int width, int height)
    {
        using var submission = SubmitMarker.Auto();
        // The native Image owns its pixel buffer after construction.
        // It can outlive this Unity frame, so it cannot borrow the texture memory.
        IntPtr nativePixels = Marshal.AllocHGlobal(frameBytes.Length);
        Mediapipe.Image image;
        try
        {
            Marshal.Copy(frameBytes, 0, nativePixels, frameBytes.Length);
            image = new Mediapipe.Image(
                Mediapipe.ImageFormat.Types.Format.Srgba,
                width, height, width * BytesPerPixel, nativePixels, ReleasePixels);
        }
        catch
        {
            Marshal.FreeHGlobal(nativePixels);
            throw;
        }

        using (image)
        {
            lastSentTimestamp = timestamp;
            landmarker.DetectAsync(image, lastSentTimestamp);
        }

        submittedFrames++;
    }

    [AOT.MonoPInvokeCallback(typeof(Mediapipe.ImageFrame.Deleter))]
    private static void FreePixels(IntPtr pointer) => Marshal.FreeHGlobal(pointer);

    private void LogCaptureStats()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        double elapsed = now - sampleStartedAt;
        if (elapsed < 2.0)
            return;

        string latency = receivedFrames == 0
            ? "-"
            : $"{totalResultTimeMs / receivedFrames:F1} ms";

        Debug.Log(
            $"[BodyHand] LIVE_STREAM | Requested {requestedWebcamFps} FPS | " +
            $"Sent {submittedFrames / elapsed:F1} FPS | Results {receivedFrames / elapsed:F1} FPS | " +
            $"Result latency {latency}", this);

        sampleStartedAt = now;
        submittedFrames = 0;
        receivedFrames = 0;
        totalResultTimeMs = 0;
    }

    private bool EnsureStarted()
    {
        if (landmarker != null)
            return true;

        if (startFailed)
            return false;

        if (!SystemInfo.supportsAsyncGPUReadback)
        {
            startFailed = true;
            Debug.LogWarning("[BodyHand] This graphics device does not support asynchronous GPU readback.", this);
            return false;
        }

        stopping = false;
        string model = Path.Combine(Application.streamingAssetsPath, "hand_landmarker.task");
        var devices = WebCamTexture.devices;
        if (!File.Exists(model) || devices.Length == 0)
        {
            startFailed = true;
            Debug.LogWarning("[BodyHand] Could not find the hand model or a webcam.", this);
            return false;
        }

        try
        {
            landmarker = HandLandmarker.CreateFromOptions(new HandLandmarkerOptions(
                new BaseOptions(modelAssetPath: model),
                RunningMode.LIVE_STREAM,
                resultCallback: OnHandResult));
            webcam = new WebCamTexture(devices[0].name, 320, 240, requestedWebcamFps);
            webcam.Play();

            sampleStartedAt = Time.realtimeSinceStartupAsDouble;
            submittedFrames = 0;
            receivedFrames = 0;
            totalResultTimeMs = 0;
            return true;
        }
        catch (Exception error)
        {
            StopTracking();
            startFailed = true;
            Debug.LogWarning($"[BodyHand] Could not start LIVE_STREAM: {error.Message}", this);
            return false;
        }
    }

    public void StopTracking()
    {
        stopping = true;
        // Finish this object's outstanding GPU copy before releasing its render texture.
        // This wait runs only when closing tracking.
        if (readbackPending)
        {
            readbackRequest.WaitForCompletion();
            readbackPending = false;
        }

        if (webcam != null)
        {
            webcam.Stop();
            Destroy(webcam);
            webcam = null;
        }

        try
        {
            // The runner can still finish callbacks while it is being closed.
            ((IDisposable)landmarker)?.Dispose();
        }
        finally
        {
            landmarker = null;
            if (captureTexture != null)
            {
                captureTexture.Release();
                Destroy(captureTexture);
                captureTexture = null;
            }
            frameBytes = null;

            lock (resultLock)
            {
                latestResultTimestamp = -1;
                latestHasHand = false;
            }

            lastReadTimestamp = -1;
            lastSentTimestamp = -1;
            lastSeen = float.NegativeInfinity;
            startFailed = false;
        }
    }

    private void OnDisable() => StopTracking();
}
