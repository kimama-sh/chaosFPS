#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using ChaosFPS.Networking;

// Works offline: all upstream texts are checked into Resources and also used by the in-game viewer.
public sealed class ThirdPartyLicenseBuildProcessor : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    public int callbackOrder => 200;
    private static string Source => Path.Combine(Application.dataPath, "Resources", "ThirdPartyLicenses");

    public void OnPreprocessBuild(BuildReport report) { Validate(Source); }

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows64 &&
            report.summary.platform != BuildTarget.StandaloneWindows &&
            report.summary.platform != BuildTarget.StandaloneOSX &&
            report.summary.platform != BuildTarget.StandaloneLinux64) return;
        string root = Path.GetDirectoryName(Path.GetFullPath(report.summary.outputPath));
        Export(Source, root);
        Debug.Log("[Licenses] THIRD_PARTY_NOTICES.txt and Licenses copied to " + root);
    }

    public static ThirdPartyLicenseCatalog Validate(string source)
    {
        string index = Path.Combine(source, "catalog.json");
        if (!File.Exists(index)) throw new BuildFailedException("License catalog missing: " + index);
        ThirdPartyLicenseCatalog catalog;
        try { catalog = JsonUtility.FromJson<ThirdPartyLicenseCatalog>(File.ReadAllText(index)); }
        catch (Exception error) { throw new BuildFailedException("Invalid license catalog: " + error.Message); }
        if (catalog == null || catalog.entries == null || catalog.entries.Length == 0)
            throw new BuildFailedException("License catalog has no entries.");
        foreach (ThirdPartyLicenseEntry entry in catalog.entries)
        {
            if (string.IsNullOrWhiteSpace(entry.title) || string.IsNullOrWhiteSpace(entry.license))
                throw new BuildFailedException("License entry needs a title and license.");
            if (entry.texts == null || entry.texts.Length == 0)
                throw new BuildFailedException("License entry has no bundled text: " + entry.title);
            foreach (string relative in entry.texts)
            {
                if (string.IsNullOrWhiteSpace(relative)) throw new BuildFailedException("Empty license path: " + entry.title);
                string path = Path.GetFullPath(Path.Combine(source, relative + ".txt"));
                string prefix = Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !File.Exists(path) || new FileInfo(path).Length == 0)
                    throw new BuildFailedException("License text missing or invalid: " + entry.title + " / " + relative);
            }
        }
        return catalog;
    }

    // Public for a lightweight export check without starting a game or doing a full player build.
    public static void Export(string source, string buildRoot)
    {
        ThirdPartyLicenseCatalog catalog = Validate(source);
        string destination = Path.GetFullPath(Path.Combine(buildRoot, "Licenses"));
        if (destination.Equals(Path.GetFullPath(source), StringComparison.OrdinalIgnoreCase) ||
            destination.StartsWith(Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase)) throw new BuildFailedException("License export destination overlaps source.");
        Directory.CreateDirectory(destination);
        var hashes = new StringBuilder();
        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories)
                     .Where(path => !path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)).OrderBy(path => path, StringComparer.Ordinal))
        {
            string relative = file.Substring(source.TrimEnd(Path.DirectorySeparatorChar).Length + 1);
            string target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(file, target, true);
            using (SHA256 sha = SHA256.Create())
                hashes.Append(BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(target))).Replace("-", "").ToLowerInvariant())
                    .Append("  Licenses/").AppendLine(relative.Replace('\\', '/'));
        }
        File.WriteAllText(Path.Combine(destination, "SHA256SUMS.txt"), hashes.ToString(), new UTF8Encoding(false));
        var summary = new StringBuilder();
        summary.AppendLine("대환장 FPS — THIRD-PARTY NOTICES / 오픈소스 및 에셋 출처")
            .AppendLine("인게임 로비 상단의 '라이선스'에서도 같은 목록과 원문을 확인할 수 있습니다.")
            .AppendLine("아래 목록과 Licenses 폴더의 원문을 함께 보존하세요. 구성요소별 라이선스는 해당 원문을 따릅니다.")
            .AppendLine("개발 도구와 포함 가능 구성요소도 보수적으로 함께 고지하며, 목록에 있다고 모두 실행 중인 것은 아닙니다.")
            .AppendLine();
        foreach (ThirdPartyLicenseEntry entry in catalog.entries)
        {
            summary.AppendLine("[" + entry.category + "] " + entry.title)
                .AppendLine(entry.author).AppendLine("License: " + entry.license)
                .AppendLine("Source: " + entry.source).AppendLine(entry.description);
            foreach (string text in entry.texts)
                summary.AppendLine("Text: Licenses/" + text + ".txt");
            summary.AppendLine();
        }
        File.WriteAllText(Path.Combine(buildRoot, "THIRD_PARTY_NOTICES.txt"), summary.ToString(), new UTF8Encoding(true));
    }

    [MenuItem("FPS Tools/Licenses/Validate bundled notices")]
    private static void ValidateMenu()
    {
        var catalog = Validate(Source);
        Debug.Log("[Licenses] Valid: " + catalog.entries.Length + " entries.");
    }

    [MenuItem("FPS Tools/Licenses/Export notices to folder")]
    private static void ExportMenu()
    {
        string target = EditorUtility.OpenFolderPanel("라이선스 동봉 폴더 선택", "", "");
        if (!string.IsNullOrEmpty(target)) Export(Source, target);
    }
}
#endif
