using System.Text;
using System.Text.RegularExpressions;

namespace BluePosts.Automation;

/// <summary>Notes for players about the addon itself. They are written with the code and kept until it reaches a stable release.</summary>
internal sealed class ReleaseNotesFile(string repoRoot)
{
    public const string FileName = "NEXT_RELEASE.md";

    private static readonly Regex CommentRegex = new("<!--.*?-->", RegexOptions.Compiled | RegexOptions.Singleline);

    private readonly string path = Path.Combine(repoRoot, FileName);

    public async Task<IReadOnlyList<string>> ReadAsync(bool isBetaRelease, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        var content = await File.ReadAllTextAsync(path, cancellationToken);
        return CommentRegex.Replace(content, string.Empty)
            .Split(["\r\n", "\n"], StringSplitOptions.None)
            .Select(line => line.TrimEnd())
            .Where(line => line.Length > 0)
            .Where(line => isBetaRelease || !line.StartsWith("- Beta:", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>Removes the released notes and keeps the comment that explains the file.</summary>
    public async Task ClearAsync(CancellationToken cancellationToken)
    {
        var content = await File.ReadAllTextAsync(path, cancellationToken);
        var comments = CommentRegex.Matches(content).Select(match => match.Value + Environment.NewLine);
        await File.WriteAllTextAsync(path, string.Concat(comments), new UTF8Encoding(false), cancellationToken);
    }
}
