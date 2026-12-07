using ApkToUnity.Services;

namespace ApkToUnity.SDK;

public sealed record ApkToUnityExportResult(
    ExtractionResult Extraction,
    AssetRipperExportResult Export);

/// <summary>In-process .NET API for running ApkToUnity locally.</summary>
public sealed class ApkToUnityClient
{
    public Task<ExtractionResult> ExtractApkAsync(
        string apkPath,
        string outputDirectory,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
        => ApkExtractor.ExtractAsync(apkPath, outputDirectory, progress, cancellationToken);

    public async Task<ApkToUnityExportResult> ExportUnityProjectAsync(
        string apkPath,
        string assetRipperExecutablePath,
        string outputDirectory,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var extraction = await ApkExtractor.ExtractAsync(
            apkPath, outputDirectory, progress, cancellationToken);

        if (extraction.UnityDataDirectory is null)
            throw new InvalidDataException(
                "The APK was unpacked, but no Unity Data directory was detected.");

        cancellationToken.ThrowIfCancellationRequested();

        var export = await AssetRipperExporter.ExportAsync(
            assetRipperExecutablePath,
            extraction.OutputDirectory,
            outputDirectory,
            progress,
            cancellationToken);

        return new ApkToUnityExportResult(extraction, export);
    }
}