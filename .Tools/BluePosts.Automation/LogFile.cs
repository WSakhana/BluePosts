using System.Text;

namespace BluePosts.Automation;

/// <summary>
/// Sends console output to a daily log file. The scheduled task runs without a console, so this is its only trace.
/// </summary>
internal sealed class LogFile : TextWriter
{
    private const int KeptDays = 30;
    private readonly StreamWriter writer;
    private readonly Lock writeLock = new();

    private LogFile(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var file in Directory.GetFiles(folder, "collector-*.log"))
        {
            if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-KeptDays))
            {
                File.Delete(file);
            }
        }

        writer = new StreamWriter(Path.Combine(folder, $"collector-{DateTime.Now:yyyy-MM-dd}.log"), append: true) { AutoFlush = true };
    }

    public override Encoding Encoding => Encoding.UTF8;

    public static LogFile Attach(string folder)
    {
        var log = new LogFile(folder);
        Console.SetOut(log);
        Console.SetError(log);
        return log;
    }

    public override void WriteLine(string? value)
    {
        lock (writeLock)
        {
            writer.WriteLine($"{DateTime.Now:HH:mm:ss} {value}");
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            writer.Dispose();
        }

        base.Dispose(disposing);
    }
}
