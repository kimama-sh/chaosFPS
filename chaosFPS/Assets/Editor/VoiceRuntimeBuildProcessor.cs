#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Keeps the large Python/runtime/model folder outside Assets and copies it after a Windows build.
public sealed class VoiceRuntimeBuildProcessor : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    public int callbackOrder => 100;
    private static string Source => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "Voice", "runtime", "VoiceRuntime"));
    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows64) return;
        // Rebuilding the Python bundle may restore its original link-only LICENSE.
        // Restore both model notices from the same committed texts used by the viewer.
        if (Directory.Exists(Path.Combine(Source, "model")))
        {
            string texts = Path.Combine(Application.dataPath, "Resources", "ThirdPartyLicenses", "Texts");
            foreach (var pair in new[] { new[] { "FunASRModel.txt", "LICENSE" }, new[] { "SenseVoiceAttribution.txt", "ATTRIBUTION.txt" } })
            {
                string original = Path.Combine(texts, pair[0]);
                if (!File.Exists(original)) throw new BuildFailedException("Model notice missing: " + original);
                File.Copy(original, Path.Combine(Source, "model", pair[1]), true);
            }
        }
        foreach (string relative in new[] { "VoiceRuntime.exe", "model/model.int8.onnx", "model/tokens.txt", "model/LICENSE", "model/ATTRIBUTION.txt", "runtime-manifest.json" })
            if (!File.Exists(Path.Combine(Source, relative)))
                throw new BuildFailedException("Voice runtime missing: " + relative + ". Run Tools/Voice/build_voice_runtime.ps1 before building.");
        if (!Directory.Exists(Path.Combine(Source, "_internal")))
            throw new BuildFailedException("VoiceRuntime/_internal is missing. Copy the whole packaged folder.");
    }
    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows64) return;
        string buildRoot = Path.GetFullPath(Path.GetDirectoryName(report.summary.outputPath));
        string target = Path.GetFullPath(Path.Combine(buildRoot, "VoiceRuntime"));
        if (!target.StartsWith(buildRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(target, Source, StringComparison.OrdinalIgnoreCase))
            throw new BuildFailedException("Invalid voice runtime destination");
        CopyDirectory(Source, target);
        Debug.Log("[Voice] Packaged speech runtime copied to " + target);
    }
    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (string path in Directory.GetFiles(source))
        {
            // The game uses the standard sounddevice backend, not the optional ASIO SDK build.
            // Do not distribute unused ASIO variants and their separate SDK obligations.
            if (Path.GetFileName(path).EndsWith("-asio.dll", StringComparison.OrdinalIgnoreCase))
                continue;
            File.Copy(path, Path.Combine(target, Path.GetFileName(path)), true);
        }
        foreach (string path in Directory.GetDirectories(source))
            CopyDirectory(path, Path.Combine(target, Path.GetFileName(path)));
    }
}
#endif
