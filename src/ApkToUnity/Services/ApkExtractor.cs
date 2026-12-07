using System.IO.Compression;
using System.Text;

namespace ApkToUnity.Services;

public sealed record ExtractionResult(string OutputDirectory, string? UnityDataDirectory, string? UnityVersion, int FileCount, long BytesWritten, IReadOnlyList<string> Findings);

public static class ApkExtractor
{
    private static readonly string[] UnityMarkers = { "globalgamemanagers", "globalgamemanagers.assets", "resources.assets", "data.unity3d", "boot.config" };

    public static async Task<ExtractionResult> ExtractAsync(string apkPath, string destination, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(apkPath)) throw new FileNotFoundException("APK file was not found.", apkPath);
        if (!string.Equals(Path.GetExtension(apkPath), ".apk", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Choose an .apk file.");
        Directory.CreateDirectory(destination);
        var fullDestination = Path.GetFullPath(destination);
        var extractedRoot = Path.Combine(fullDestination, "APK_Contents");
        Directory.CreateDirectory(extractedRoot);
        int count = 0; long bytes = 0;
        var findings = new List<string>();
        using var archive = ZipFile.OpenRead(apkPath);
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(entry.Name)) continue;
            var relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
            var target = Path.GetFullPath(Path.Combine(extractedRoot, relative));
            if (!target.StartsWith(extractedRoot + Path.DirectorySeparatorChar, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                throw new InvalidDataException($"Unsafe archive path rejected: {entry.FullName}");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await using var input = entry.Open();
            await using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 128, true);
            await input.CopyToAsync(output, cancellationToken);
            count++; bytes += entry.Length;
            if (count % 100 == 0) progress?.Report($"Extracted {count:N0} files…");
        }

        var dataDirs = Directory.GetDirectories(extractedRoot, "Data", SearchOption.AllDirectories)
            .Where(d => d.Contains("assets", StringComparison.OrdinalIgnoreCase) || Directory.EnumerateFiles(d, "globalgamemanagers", SearchOption.TopDirectoryOnly).Any())
            .ToList();
        var unityData = dataDirs.FirstOrDefault(d => UnityMarkers.Any(m => File.Exists(Path.Combine(d, m))) || Directory.Exists(Path.Combine(d, "Managed")) || Directory.Exists(Path.Combine(d, "il2cpp_data")));
        if (unityData is null)
        {
            var marker = Directory.EnumerateFiles(extractedRoot, "globalgamemanagers", SearchOption.AllDirectories).FirstOrDefault();
            if (marker is not null) unityData = Path.GetDirectoryName(marker);
        }
        if (unityData is not null) findings.Add($"Unity data directory: {Path.GetRelativePath(extractedRoot, unityData)}");
        if (File.Exists(Path.Combine(extractedRoot, "lib", "arm64-v8a", "libil2cpp.so")) || Directory.EnumerateFiles(extractedRoot, "libil2cpp.so", SearchOption.AllDirectories).Any()) findings.Add("IL2CPP native runtime detected.");
        if (Directory.EnumerateFiles(extractedRoot, "global-metadata.dat", SearchOption.AllDirectories).Any()) findings.Add("IL2CPP global-metadata.dat found.");
        if (Directory.EnumerateFiles(extractedRoot, "*.dex", SearchOption.AllDirectories).Any()) findings.Add("Android DEX bytecode found.");
        if (unityData is null) findings.Add("No standard Unity Data directory found. Check APK_Contents manually; content may be split or packed.");
        var version = FindUnityVersion(unityData, extractedRoot);
        if (version is not null) findings.Add($"Unity version: {version}");
        var report = new List<string> {
            "APK to Unity — extraction report", $"Source: {Path.GetFileName(apkPath)}", $"Files extracted: {count}", $"Uncompressed bytes: {bytes}", $"Unity version: {version ?? "Not detected"}", $"Unity Data: {unityData ?? "Not detected"}", "", "Findings:"
        };
        report.AddRange(findings);
        await File.WriteAllLinesAsync(Path.Combine(fullDestination, "extraction-report.txt"), report, cancellationToken);
        return new ExtractionResult(extractedRoot, unityData, version, count, bytes, findings);
    }

    private static string? FindUnityVersion(string? dataDirectory, string root)
    {
        var candidates = new List<string>();
        if (dataDirectory is not null) candidates.AddRange(new[] { Path.Combine(dataDirectory, "globalgamemanagers"), Path.Combine(dataDirectory, "data.unity3d") });
        candidates.AddRange(Directory.EnumerateFiles(root, "globalgamemanagers", SearchOption.AllDirectories).Take(3));
        foreach (var file in candidates.Where(File.Exists))
        {
            try
            {
                using var stream = File.OpenRead(file);
                var buffer = new byte[(int)Math.Min(stream.Length, 2_000_000)];
                _ = stream.Read(buffer, 0, buffer.Length);
                var text = Encoding.ASCII.GetString(buffer);
                var match = System.Text.RegularExpressions.Regex.Match(text, @"\b\d{4}\.\d+\.\d+[abfp]?\d*\b");
                if (match.Success) return match.Value;
            }
            catch { }
        }
        return null;
    }
}
