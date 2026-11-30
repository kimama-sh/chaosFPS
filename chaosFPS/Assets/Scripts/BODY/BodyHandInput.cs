using System;
using System.IO;
using System.Runtime.InteropServices;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.HandLandmarker;
using UnityEngine;

public sealed class BodyHandInput : MonoBehaviour
{
    private const float TrackingTimeout = 0.25f;
    private const int BytesPerPixel = 4;

    [SerializeField] private bool mirrorX = true;
    [SerializeField, Range(15, 60)] private int requestedWebcamFps = 30;

    private static readonly Mediapipe.ImageFrame.Deleter ReleasePixels = FreePixels;
    private readonly object resultLock = new object();

    private WebCamTexture webcam;
    private Texture2D frame;
    private Color32[] pixels;
    private Color32[] flippedPixels;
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
        if (!awaitingResult && webcam.didUpdateThisFrame &&
            webcam.width > 16 && webcam.height > 16)
        {
            try
            {
                SendFrame(nowMs);
            }
            catch (Exception error)
            {
                StopTracking();
                startFailed = true;
                Debug.LogWarning($"[BodyHand] LIVE_STREAM input failed: {error.Message}", this);
                return false;
            }
        }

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

    private void SendFrame(long nowMs)
    {
        int width = webcam.width;
        int height = webcam.height;
        if (frame == null || frame.width != width || frame.height != height)
        {
            if (frame != null)
                Destroy(frame);

            frame = new Texture2D(width, height, TextureFormat.RGBA32, false);
            pixels = new Color32[width * height];
            flippedPixels = new Color32[pixels.Length];
            frameBytes = new byte[pixels.Length * BytesPerPixel];
        }

        webcam.GetPixels32(pixels);
        Color32[] input = pixels;
        if (!webcam.videoVerticallyMirrored)
        {
            for (int row = 0; row < height; row++)
                Array.Copy(pixels, row * width, flippedPixels, (height - 1 - row) * width, width);

            input = flippedPixels;
        }

        frame.SetPixels32(input);
        frame.GetRawTextureData<byte>().CopyTo(frameBytes);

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
            lastSentTimestamp = Math.Max(lastSentTimestamp + 1, nowMs);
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
            webcam = new WebCamTexture(devices[0].name, 640, 480, requestedWebcamFps);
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
            if (frame != null)
                Destroy(frame);
            frame = null;
            pixels = null;
            flippedPixels = null;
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
