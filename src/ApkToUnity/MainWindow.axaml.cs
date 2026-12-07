using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ApkToUnity.Services;
using System.Diagnostics;

namespace ApkToUnity;

public partial class MainWindow : Window
{
    private string? _lastOutput;
    private string? _lastUnityProject;
    private CancellationTokenSource? _activeOperation;

    public MainWindow() => InitializeComponent();

    private async void BrowseApk_Click(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new()
        {
            Title = "Select Android APK",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("Android APK") { Patterns = new[] { "*.apk" } } }
        });
        if (files.Count == 0) return;
        ApkPathBox.Text = files[0].Path.LocalPath;
        if (string.IsNullOrWhiteSpace(OutputPathBox.Text))
            OutputPathBox.Text = Path.Combine(Path.GetDirectoryName(files[0].Path.LocalPath)!, Path.GetFileNameWithoutExtension(files[0].Name) + "_UnityExport");
    }

    private async void BrowseAssetRipper_Click(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new()
        {
            Title = "Select AssetRipper executable",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("Application executable") { Patterns = OperatingSystem.IsWindows() ? new[] { "*.exe" } : new[] { "*" } } }
        });
        if (files.Count > 0) AssetRipperPathBox.Text = files[0].Path.LocalPath;
    }

    private async void BrowseOutput_Click(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = "Choose export folder", AllowMultiple = false });
        if (folders.Count > 0) OutputPathBox.Text = folders[0].Path.LocalPath;
    }

    private async void Extract_Click(object? sender, RoutedEventArgs e)
    {
        var apk = ApkPathBox.Text?.Trim();
        var engine = AssetRipperPathBox.Text?.Trim();
        var output = OutputPathBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(apk) || string.IsNullOrWhiteSpace(output) || string.IsNullOrWhiteSpace(engine))
        {
            StatusText.Text = "Choose an APK, AssetRipper executable, and output folder.";
            return;
        }
        if (!File.Exists(engine))
        {
            StatusText.Text = "AssetRipper executable was not found. Select its executable file.";
            return;
        }

        _activeOperation?.Dispose();
        _activeOperation = new CancellationTokenSource();
        var token = _activeOperation.Token;
        ExtractButton.IsEnabled = false;
        OpenFolderButton.IsEnabled = false;
        OpenUnityButton.IsEnabled = false;
        Progress.IsIndeterminate = true;
        Progress.Value = 0;
        DetailsText.Text = "";

        try
        {
            var progress = new Progress<string>(message => StatusText.Text = message);
            var extraction = await ApkExtractor.ExtractAsync(apk, output, progress, token);
            if (extraction.UnityDataDirectory is null)
                throw new InvalidDataException("The APK was unpacked, but no Unity Data directory was detected. AssetRipper export cannot continue.");

            var export = await AssetRipperExporter.ExportAsync(
                engine, extraction.OutputDirectory, output, progress, token);

            _lastOutput = output;
            _lastUnityProject = export.UnityProjectDirectory;
            OpenFolderButton.IsEnabled = true;
            OpenUnityButton.IsEnabled = Directory.Exists(_lastUnityProject);
            Progress.IsIndeterminate = false;
            Progress.Value = 100;
            StatusText.Text = "Export finished.";
            DetailsText.Text =
                $"APK files extracted: {extraction.FileCount:N0}\n" +
                $"Unity version detected: {extraction.UnityVersion ?? "Not detected"}\n" +
                $"Editable Unity project: {export.UnityProjectDirectory}\n" +
                $"Primary assets: {export.PrimaryAssetsDirectory}\n" +
                $"OBJ models converted: {export.ObjCount:N0}\n" +
                $"PNG textures found: {export.PngCount:N0}\n" +
                $"WAV audio found: {export.WavCount:N0}\n" +
                $"Other audio found: {export.OtherAudioCount:N0}\n\n" +
                string.Join("\n", extraction.Findings) +
                "\n\nUnity scenes and prefabs remain in the editable project. OBJ conversion is geometry-focused; material/rig/animation fidelity remains in the Unity project and source GLB files.";
        }
        catch (OperationCanceledException)
        {
            Progress.IsIndeterminate = false;
            StatusText.Text = "Operation cancelled.";
            DetailsText.Text = "Files already exported remain in the output folder.";
        }
        catch (Exception ex)
        {
            Progress.IsIndeterminate = false;
            StatusText.Text = "Export failed.";
            DetailsText.Text = ex.Message;
        }
        finally
        {
            ExtractButton.IsEnabled = true;
            _activeOperation?.Dispose();
            _activeOperation = null;
        }
    }

    private void OpenFolder_Click(object? sender, RoutedEventArgs e) => OpenPath(_lastOutput);
    private void OpenUnity_Click(object? sender, RoutedEventArgs e) => OpenPath(_lastUnityProject);

    private void OpenPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
        try { Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true }); }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }
}