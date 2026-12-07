using Avalonia.Controls;
using Avalonia.Platform.Storage;
using ApkToUnity.Services;
using System.Diagnostics;
using System.Text.Json;

namespace ApkToUnity;

public partial class MainWindow : Window
{
    private string? _apkPath, _enginePath, _outputPath, _lastOutput, _lastUnityProject;
    private bool _exportRunning;

    public MainWindow()
    {
        InitializeComponent();
        AppWebView.WebMessageReceived += AppWebView_WebMessageReceived;
        Opened += async (_, _) => await LoadInterfaceAsync();
    }

    private async Task LoadInterfaceAsync()
    {
        try
        {
            var html = ReadEmbeddedInterface();
            Directory.CreateDirectory(ErrorReporter.ErrorDirectory);
            var uiPath = Path.Combine(ErrorReporter.ErrorDirectory, "index.html");
            await File.WriteAllTextAsync(uiPath, html);
            AppWebView.Source = new Uri(uiPath);
        }
        catch (Exception ex) { await ShowErrorAsync(ex, "Loading the HTML interface"); }
    }

    private static string ReadEmbeddedInterface()
    {
        var assembly = typeof(MainWindow).Assembly;
        var resource = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("Assets.index.html", StringComparison.Ordinal));
        if (resource is null) throw new FileNotFoundException("The embedded HTML interface resource was not found.");
        using var stream = assembly.GetManifestResourceStream(resource) ?? throw new FileNotFoundException("The embedded HTML interface could not be opened.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private async void AppWebView_WebMessageReceived(object? sender, WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.Body);
            var action = doc.RootElement.GetProperty("action").GetString();
            switch (action)
            {
                case "browseApk": await BrowseApkAsync(); break;
                case "browseEngine": await BrowseEngineAsync(); break;
                case "browseOutput": await BrowseOutputAsync(); break;
                case "startExport": await StartExportAsync(); break;
                case "openOutput": OpenPath(_lastOutput); break;
                case "openProject": OpenPath(_lastUnityProject); break;
            }
        }
        catch (Exception ex) { await ShowErrorAsync(ex, "Handling a desktop interface action"); }
    }

    private async Task BrowseApkAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new()
        {
            Title = "Select Android APK", AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("Android APK") { Patterns = new[] { "*.apk" } } }
        });
        if (files.Count == 0) return;
        _apkPath = files[0].Path.LocalPath;
        if (string.IsNullOrWhiteSpace(_outputPath))
            _outputPath = Path.Combine(Path.GetDirectoryName(_apkPath)!, Path.GetFileNameWithoutExtension(files[0].Name) + "_UnityExport");
        await UpdateUiAsync(new { apk = _apkPath, output = _outputPath });
    }

    private async Task BrowseEngineAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new()
        {
            Title = "Select AssetRipper executable", AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("Application executable") { Patterns = OperatingSystem.IsWindows() ? new[] { "*.exe" } : new[] { "*" } } }
        });
        if (files.Count == 0) return;
        _enginePath = files[0].Path.LocalPath;
        await UpdateUiAsync(new { engine = _enginePath });
    }

    private async Task BrowseOutputAsync()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = "Choose export folder", AllowMultiple = false });
        if (folders.Count == 0) return;
        _outputPath = folders[0].Path.LocalPath;
        await UpdateUiAsync(new { output = _outputPath });
    }

    private async Task StartExportAsync()
    {
        if (_exportRunning) return;
        if (string.IsNullOrWhiteSpace(_apkPath) || string.IsNullOrWhiteSpace(_enginePath) || string.IsNullOrWhiteSpace(_outputPath))
        {
            await UpdateUiAsync(new { status = "Complete all three selections first.", state = "error" });
            return;
        }
        if (!File.Exists(_apkPath))
        {
            await ShowErrorAsync(new FileNotFoundException("The selected APK file could not be found.", _apkPath), "Validating APK input");
            return;
        }
        if (!File.Exists(_enginePath))
        {
            await ShowErrorAsync(new FileNotFoundException("The AssetRipper executable could not be found.", _enginePath), "Validating AssetRipper engine");
            return;
        }

        _exportRunning = true;
        await UpdateUiAsync(new { busy = true, progress = 0, status = "Preparing export…", state = "busy", detail = "Checking APK contents and preparing output directories." });
        try
        {
            var progress = new Progress<string>(message => _ = UpdateUiAsync(new { status = message, state = "busy" }));
            var extraction = await ApkExtractor.ExtractAsync(_apkPath, _outputPath, progress, CancellationToken.None);
            if (extraction.UnityDataDirectory is null)
                throw new InvalidDataException("The APK was unpacked, but no Unity Data directory was detected. AssetRipper export cannot continue.");
            await UpdateUiAsync(new { progress = 35, detail = "APK unpacked. AssetRipper is exporting the Unity project and primary assets." });
            var export = await AssetRipperExporter.ExportAsync(_enginePath, extraction.OutputDirectory, _outputPath, progress, CancellationToken.None);
            _lastOutput = _outputPath;
            _lastUnityProject = export.UnityProjectDirectory;
            await UpdateUiAsync(new
            {
                busy = false, progress = 100, status = "Export finished successfully", state = "good",
                detail = $"Unity version: {extraction.UnityVersion ?? "Not detected"}\nProject: {export.UnityProjectDirectory}\nPrimary assets: {export.PrimaryAssetsDirectory}\nPNG textures: {export.PngCount:N0} · WAV audio: {export.WavCount:N0} · Other audio: {export.OtherAudioCount:N0}",
                files = extraction.FileCount.ToString("N0"), models = export.ObjCount.ToString("N0"),
                openOutput = true, openProject = Directory.Exists(_lastUnityProject)
            });
        }
        catch (Exception ex) { await ShowErrorAsync(ex, "APK extraction and AssetRipper export"); }
        finally { _exportRunning = false; await UpdateUiAsync(new { busy = false }); }
    }

    private async Task ShowErrorAsync(Exception exception, string context)
    {
        string path;
        try { path = await ErrorReporter.ReportAsync(exception, context); }
        catch (Exception logException) { path = ErrorReporter.ErrorFilePath; exception = new AggregateException(exception, logException); }
        await UpdateUiAsync(new
        {
            status = "Opps youve hit a error!", state = "error",
            detail = $"Go to {path} to review it.\nThe error report was also sent to the configured webhook, if one is set.",
            busy = false
        });
    }

    private async Task UpdateUiAsync<T>(T data)
    {
        try { await AppWebView.InvokeScript($"window.appUpdate({JsonSerializer.Serialize(data)});"); }
        catch { /* The WebView may not have completed loading yet. */ }
    }

    private void OpenPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
        try { Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true }); }
        catch (Exception ex) { _ = ShowErrorAsync(ex, "Opening an exported folder"); }
    }
}