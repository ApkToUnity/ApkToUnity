using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ApkToUnity.Services;
using System.Diagnostics;

namespace ApkToUnity;

public partial class MainWindow : Window
{
    private string? _lastOutput;
    private string? _lastUnityData;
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
            OutputPathBox.Text = Path.Combine(Path.GetDirectoryName(files[0].Path.LocalPath)!, Path.GetFileNameWithoutExtension(files[0].Name) + "_unpacked");
    }

    private async void BrowseOutput_Click(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = "Choose extraction folder", AllowMultiple = false });
        if (folders.Count > 0) OutputPathBox.Text = folders[0].Path.LocalPath;
    }

    private async void Extract_Click(object? sender, RoutedEventArgs e)
    {
        var apk = ApkPathBox.Text?.Trim();
        var output = OutputPathBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(apk) || string.IsNullOrWhiteSpace(output))
        {
            StatusText.Text = "Choose an APK and destination folder first.";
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
            var result = await ApkExtractor.ExtractAsync(apk, output, progress, token);
            _lastOutput = output;
            _lastUnityData = result.UnityDataDirectory;
            OpenFolderButton.IsEnabled = true;
            OpenUnityButton.IsEnabled = !string.IsNullOrWhiteSpace(_lastUnityData) && Directory.Exists(_lastUnityData);
            Progress.IsIndeterminate = false;
            Progress.Value = 100;
            StatusText.Text = $"Unpack complete — {result.FileCount:N0} files";
            DetailsText.Text =
                $"APK contents: {result.OutputDirectory}\n" +
                $"Extracted size: {FormatBytes(result.BytesWritten)}\n" +
                $"Unity version: {result.UnityVersion ?? "Not detected"}\n" +
                $"Unity Data: {result.UnityDataDirectory ?? "Not detected"}\n\n" +
                string.Join("\n", result.Findings) +
                "\n\nAsset conversion is not included in Beta 1. Open the detected Data folder in a compatible Unity asset exporter.";
        }
        catch (OperationCanceledException)
        {
            Progress.IsIndeterminate = false;
            StatusText.Text = "Unpack cancelled.";
            DetailsText.Text = "The current extraction was cancelled. Files already written remain in the output folder.";
        }
        catch (Exception ex)
        {
            Progress.IsIndeterminate = false;
            StatusText.Text = "Unpack failed.";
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
    private void OpenUnity_Click(object? sender, RoutedEventArgs e) => OpenPath(_lastUnityData);

    private void OpenPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
        try { Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true }); }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }

    private static string FormatBytes(long bytes) => bytes switch
    {
        >= 1_073_741_824 => $"{bytes / 1_073_741_824d:0.##} GB",
        >= 1_048_576 => $"{bytes / 1_048_576d:0.##} MB",
        >= 1024 => $"{bytes / 1024d:0.##} KB",
        _ => $"{bytes} B"
    };
}