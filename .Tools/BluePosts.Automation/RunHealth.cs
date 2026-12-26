using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace BluePosts.Automation;

/// <summary>
/// Counts scheduled runs that fail in a row and shows a Windows notification when the collector looks stuck.
/// A run counts as failed from its start until it completes, so a run stopped half-way is counted too.
/// </summary>
internal sealed class RunHealth
{
    private const int AlertAfterFailedRuns = 4;
    private const int MaxErrorLength = 180;
    private static readonly TimeSpan AlertInterval = TimeSpan.FromHours(24);

    private readonly string path;
    private State state;

    private RunHealth(string folder)
    {
        path = Path.Combine(folder, "health.json");
        state = Load(path);
    }

    public static RunHealth Begin(string folder)
    {
        var health = new RunHealth(folder);
        var lastAlert = health.state.LastAlert;
        if (health.state.FailedRuns >= AlertAfterFailedRuns && (lastAlert is null || DateTimeOffset.UtcNow - lastAlert > AlertInterval))
        {
            ShowNotification(
                "BluePosts collector needs attention",
                $"{health.state.FailedRuns} failed runs in a row. {health.state.LastError ?? "The last run did not finish."} Logs: {folder}");
            lastAlert = DateTimeOffset.UtcNow;
        }

        health.Save(new State(health.state.FailedRuns + 1, lastAlert, null));
        return health;
    }

    public void Complete() => Save(new State(0, null, null));

    public void Fail(string error)
    {
        var line = error.ReplaceLineEndings(" ");
        Save(state with { LastError = line.Length > MaxErrorLength ? line[..MaxErrorLength] + "..." : line });
    }

    private void Save(State newState)
    {
        state = newState;
        File.WriteAllText(path, JsonSerializer.Serialize(state));
    }

    private static State Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<State>(File.ReadAllText(path)) ?? new State(0, null, null) : new State(0, null, null);
        }
        catch (JsonException)
        {
            return new State(0, null, null);
        }
    }

    // Windows PowerShell can show a notification without extra packages. The text goes through the environment, never into the script.
    private static void ShowNotification(string title, string message)
    {
        Console.WriteLine($"[health] {title}: {message}");
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        const string script =
            """
            [Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null
            $xml = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02)
            $text = $xml.GetElementsByTagName('text')
            $text.Item(0).AppendChild($xml.CreateTextNode($env:BLUEPOSTS_ALERT_TITLE)) | Out-Null
            $text.Item(1).AppendChild($xml.CreateTextNode($env:BLUEPOSTS_ALERT_MESSAGE)) | Out-Null
            $app = '{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe'
            [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier($app).Show([Windows.UI.Notifications.ToastNotification]::new($xml))
            """;

        try
        {
            var startInfo = new ProcessStartInfo(
                "powershell.exe",
                ["-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes("$ErrorActionPreference = 'Stop'\n" + script))])
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            startInfo.Environment["BLUEPOSTS_ALERT_TITLE"] = title;
            startInfo.Environment["BLUEPOSTS_ALERT_MESSAGE"] = message;

            using var process = Process.Start(startInfo);
            if (process is null || !process.WaitForExit(TimeSpan.FromSeconds(30)) || process.ExitCode != 0)
            {
                Console.WriteLine("[health] The notification could not be shown.");
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Console.WriteLine($"[health] The notification could not be shown: {exception.Message}");
        }
    }

    private sealed record State(int FailedRuns, DateTimeOffset? LastAlert, string? LastError);
}
