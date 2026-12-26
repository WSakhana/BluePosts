using System.Diagnostics;

namespace BluePosts.Automation;

internal static class GitHubCli
{
    /// <summary>Reads the token GitHub CLI keeps in the Windows credential store, so it is never written to disk.</summary>
    public static async Task<string> GetTokenAsync(string account, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo("gh", ["auth", "token", "--hostname", "github.com", "--user", account])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("GitHub CLI could not be started.");
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        var token = (await output).Trim();
        return process.ExitCode == 0 && token.Length > 0
            ? token
            : throw new InvalidOperationException($"No GitHub token for {account}. Run 'gh auth login'. {(await error).Trim()}");
    }
}
