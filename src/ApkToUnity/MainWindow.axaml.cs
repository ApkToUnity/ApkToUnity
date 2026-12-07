using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ApkToUnity.Services;
using System.Diagnostics;

namespace ApkToUnity;

public partial class MainWindow : Window
{
    private string? _lastOutput;
    public MainWindow() => InitializeComponent();

    private async void BrowseApk_Click(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = "Select Android APK", AllowMultiple = false, FileTypeFilter = new[] { new FilePickerFileType("Android APK") { Patterns = new[] { "*.apk" } } } });
        if (files.Count > 0) { ApkPathBox.Text = files[0].Path.LocalPath; if (string.IsNullOrWhiteSpace(OutputPathBox.Text)) OutputPathBox.Text = Path.Combine(Path.GetDirectoryName(files[0].Path.LocalPath)!, Path.GetFileNameWithoutExtension(files[0].Name) + "_unpacked"); }
    }

    private async void BrowseOutput_Click(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = "Choose extraction folder", AllowMultiple = false });
        if (folders.Count > 0) OutputPathBox.Text = folders[0].Path.LocalPath;
    }

    private async void Extract_Click(object? sender, RoutedEventArgs e)
    {
        var apk = ApkPathBox.Text?.Trim(); var output = OutputPathBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(apk) || string.IsNullOrWhiteSpace(output)) { StatusText.Text = "Select an APK and an output folder first."; return; }
        ExtractButton.IsEnabled = false; OpenFolderButton.IsEnabled = false; Progress.IsIndeterminate = true; DetailsText.Text = "";
        try
        {
            var progress = new Progress<string>(s => StatusText.Text = s);
            var result = await ApkExtractor.ExtractAsync(apk, output, progress);
            _lastOutput = output; OpenFolderButton.IsEnabled = true; Progress.IsIndeterminate = false; Progress.Value = 100;
            StatusText.Text = $"Extraction complete — {result.FileCount:N0} files";
            DetailsText.Text = $"Extracted contents: {result.OutputDirectory}\nTotal uncompressed size: {FormatBytes(result.BytesWritten)}\nUnity version: {result.UnityVersion ?? "Not detected"}\n\n{string.Join("\n", result.Findings)}\n\nNext: open the detected Unity Data folder with an asset exporter to convert models, textures, audio, scenes, and prefabs.";
        }
        catch (Exception ex) { Progress.IsIndeterminate = false; StatusText.Text = "Extraction failed"; DetailsText.Text = ex.Message; }
        finally { ExtractButton.IsEnabled = true; }
    }

    private void OpenFolder_Click(object? sender, RoutedEventArgs e)
    {
        if (_lastOutput is null || !Directory.Exists(_lastOutput)) return;
        try { Process.Start(new ProcessStartInfo { FileName = _lastOutput, UseShellExecute = true }); }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }

    private static string FormatBytes(long bytes) => bytes switch { >= 1_073_741_824 => $"{bytes / 1_073_741_824d:0.##} GB", >= 1_048_576 => $"{bytes / 1_048_576d:0.##} MB", >= 1024 => $"{bytes / 1024d:0.##} KB", _ => $"{bytes} B" };
}
