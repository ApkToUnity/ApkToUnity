using System.Net.Http.Json;
using System.Reflection;

namespace ApkToUnity.Services;

public static class ErrorReporter
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(6) };
    public static string ErrorDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ApkToUnity");
    public static string ErrorFilePath => Path.Combine(ErrorDirectory, "error.txt");

    public static async Task<string> ReportAsync(Exception exception, string context)
    {
        Directory.CreateDirectory(ErrorDirectory);
        var timestamp = DateTimeOffset.UtcNow;
        var entry = $"[{timestamp:O}] {context}{Environment.NewLine}{exception}{Environment.NewLine}------------------------------------------------------------{Environment.NewLine}{Environment.NewLine}";
        await File.AppendAllTextAsync(ErrorFilePath, entry);

        var webhook = Environment.GetEnvironmentVariable("APKTOUNITY_ERROR_WEBHOOK_URL");
        if (Uri.TryCreate(webhook, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
        {
            try
            {
                var message = Redact(exception.Message);
                if (message.Length > 1200) message = message[..1200] + "…";
                var payload = new
                {
                    username = "APK to Unity Error Reporter",
                    content = $"APK to Unity error. Context: {context}. Type: {exception.GetType().Name}. Message: {message}",
                    application = "APK to Unity",
                    version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown",
                    timestamp,
                    context,
                    error_type = exception.GetType().FullName,
                    message
                };
                using var response = await Http.PostAsJsonAsync(uri, payload);
                response.EnsureSuccessStatusCode();
            }
            catch { /* Local logging remains available if the webhook fails. */ }
        }
        return ErrorFilePath;
    }

    public static void ReportFatal(Exception exception, string context)
    {
        try { ReportAsync(exception, context).GetAwaiter().GetResult(); }
        catch { /* Never mask the original fatal exception. */ }
    }

    private static string Redact(string message)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return string.IsNullOrWhiteSpace(home) ? message : message.Replace(home, "<user-home>", StringComparison.OrdinalIgnoreCase);
    }
}