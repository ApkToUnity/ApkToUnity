using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace ApkToUnity.Services;

public sealed record ExtractionResult(
    string OutputDirectory,
    string? UnityDataDirectory,
    string? UnityVersion,
    int FileCount,
    long BytesWritten,
    IReadOnlyList<string> Findings);

public static class ApkExtractor
{
    private static readonly string[] UnityMarkers =
    {
        "globalgamemanagers", "globalgamemanagers.assets",
        "resources.assets", "data.unity3d", "boot.config"
    };

    public static async Task<ExtractionResult> ExtractAsync(
        string apkPath,
        string destination,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(apkPath))
            throw new FileNotFoundException("APK file was not found.", apkPath);

        if (!string.Equals(Path.GetExtension(apkPath), ".apk", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose an Android .apk file.");

        var fullDestination = Path.GetFullPath(destination);
        var extractedRoot = Path.Combine(fullDestination, "APK_Contents");

        if (Directory.Exists(extractedRoot) && Directory.EnumerateFileSystemEntries(extractedRoot).Any())
            throw new IOException($"The destination already contains an extraction: {extractedRoot}. Choose a new output folder to avoid overwriting files.");

        // Check the archive before creating or extracting any APK contents.
        using var archive = ZipFile.OpenRead(apkPath);
        var protectionMarker = archive.Entries.FirstOrDefault(entry =>
        {
            var normalized = entry.FullName.Replace('\\', '/').TrimStart('/');
            return normalized.EndsWith("StreamingAssets/ApkToUnity/DO_NOT_EXTRACT", StringComparison.OrdinalIgnoreCase)
                || normalized.Equals("ApkToUnity/DO_NOT_EXTRACT", StringComparison.OrdinalIgnoreCase);
        });
        if (protectionMarker is not null)
            throw new InvalidDataException("Extraction blocked: this Unity application includes the ApkToUnity Protection SDK and its developer has disabled extraction.");

        Directory.CreateDirectory(fullDestination);
        Directory.CreateDirectory(extractedRoot);

        int count = 0;
        long bytes = 0;
        var findings = new List<string>();
        var seenPaths = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        {
            var files = archive.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToArray();
            long totalBytes = files.Sum(e => e.Length);
            progress?.Report($"Preparing {files.Length:N0} files ({FormatBytes(totalBytes)})…");

            foreach (var entry in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Reject Unix symbolic links and path traversal before creating anything.
                var unixType = (entry.ExternalAttributes >> 16) & 0xF000;
                if (unixType == 0xA000)
                    throw new InvalidDataException($"Symbolic link entry rejected: {entry.FullName}");

                var normalized = entry.FullName.Replace('\\', '/');
                if (normalized.StartsWith('/') || Regex.IsMatch(normalized, @"^[A-Za-z]:"))
                    throw new InvalidDataException($"Absolute archive path rejected: {entry.FullName}");

                var segments = normalized.Split('/');
                if (segments.Any(s => s == ".." || s == "."))
                    throw new InvalidDataException($"Unsafe archive path rejected: {entry.FullName}");

                var relative = string.Join(Path.DirectorySeparatorChar, segments);
                var target = Path.GetFullPath(Path.Combine(extractedRoot, relative));
                var rootPrefix = extractedRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!target.StartsWith(rootPrefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                    throw new InvalidDataException($"Unsafe archive path rejected: {entry.FullName}");

                if (!seenPaths.Add(target))
                    throw new InvalidDataException($"Duplicate archive path rejected: {entry.FullName}");

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await using var input = entry.Open();
                await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, useAsync: true);
                await input.CopyToAsync(output, 131072, cancellationToken);

                count++;
                bytes += entry.Length;
                if (count % 50 == 0 || count == files.Length)
                    progress?.Report($"Unpacked {count:N0} / {files.Length:N0} files — {FormatBytes(bytes)}");
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        var unityData = FindUnityDataDirectory(extractedRoot);
        if (unityData is not null)
            findings.Add($"Unity data directory: {Path.GetRelativePath(extractedRoot, unityData)}");

        if (Directory.EnumerateFiles(extractedRoot, "libil2cpp.so", SearchOption.AllDirectories).Any())
            findings.Add("IL2CPP native runtime detected.");

        if (Directory.EnumerateFiles(extractedRoot, "global-metadata.dat", SearchOption.AllDirectories).Any())
            findings.Add("IL2CPP global-metadata.dat found.");

        if (Directory.EnumerateFiles(extractedRoot, "*.dex", SearchOption.AllDirectories).Any())
            findings.Add("Android DEX bytecode found.");

        if (Directory.EnumerateFiles(extractedRoot, "*.assets", SearchOption.AllDirectories).Any())
            findings.Add("Unity serialized asset files detected.");

        if (Directory.EnumerateFiles(extractedRoot, "*.bundle", SearchOption.AllDirectories).Any())
            findings.Add("Unity AssetBundle files detected.");

        if (unityData is null)
            findings.Add("No standard Unity Data directory found. The game may use split APKs, encrypted/packed content, or a nonstandard layout.");

        var version = FindUnityVersion(unityData, extractedRoot);
        if (version is not null)
            findings.Add($"Unity version: {version}");

        var report = new List<string>
        {
            "APK to Unity — Beta 1 extraction report",
            $"Source: {Path.GetFileName(apkPath)}",
            $"Files extracted: {count}",
            $"Uncompressed bytes: {bytes}",
            $"Unity version: {version ?? "Not detected"}",
            $"Unity Data: {unityData ?? "Not detected"}",
            "",
            "Findings:"
        };
        report.AddRange(findings);
        await File.WriteAllLinesAsync(Path.Combine(fullDestination, "extraction-report.txt"), report, cancellationToken);

        progress?.Report("Extraction report written.");
        return new ExtractionResult(extractedRoot, unityData, version, count, bytes, findings);
    }

    private static string? FindUnityDataDirectory(string root)
    {
        var candidates = Directory.EnumerateFiles(root, "globalgamemanagers", SearchOption.AllDirectories)
            .Select(Path.GetDirectoryName)
            .Where(p => p is not null)
            .Cast<string>()
            .ToList();

        foreach (var directory in candidates)
        {
            if (UnityMarkers.Any(marker => File.Exists(Path.Combine(directory, marker))) ||
                Directory.Exists(Path.Combine(directory, "Managed")) ||
                Directory.Exists(Path.Combine(directory, "il2cpp_data")))
                return directory;
        }

        return candidates.FirstOrDefault();
    }

    private static string? FindUnityVersion(string? dataDirectory, string root)
    {
        var candidates = new List<string>();
        if (dataDirectory is not null)
        {
            candidates.Add(Path.Combine(dataDirectory, "globalgamemanagers"));
            candidates.Add(Path.Combine(dataDirectory, "data.unity3d"));
        }
        candidates.AddRange(Directory.EnumerateFiles(root, "globalgamemanagers", SearchOption.AllDirectories).Take(5));

        foreach (var file in candidates.Where(File.Exists))
        {
            try
            {
                using var stream = File.OpenRead(file);
                var buffer = new byte[(int)Math.Min(stream.Length, 2_000_000)];
                _ = stream.Read(buffer, 0, buffer.Length);
                var text = Encoding.ASCII.GetString(buffer);
                var match = Regex.Match(text, @"\b\d{4}\.\d+\.\d+[abfp]?\d*\b");
                if (match.Success) return match.Value;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return null;
    }

    private static string FormatBytes(long bytes) => bytes switch
    {
        >= 1_073_741_824 => $"{bytes / 1_073_741_824d:0.##} GB",
        >= 1_048_576 => $"{bytes / 1_048_576d:0.##} MB",
        >= 1024 => $"{bytes / 1024d:0.##} KB",
        _ => $"{bytes} B"
    };
}