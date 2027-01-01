using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace BluePosts.Automation;

internal sealed class ChangelogUpdater(string changelogPath, string latestChangelogPath)
{
    private const int MaxListedTitles = 6;

    private const string Months = "January|February|March|April|May|June|July|August|September|October|November|December";

    // "December 21", "December 21st" and "21 December" are the same day in the American and European versions of a post.
    private static readonly Regex DateRegex = new(
        $@"\b(?:(?<month>{Months})\s+(?<day>\d{{1,2}})(?:st|nd|rd|th)?|(?<day>\d{{1,2}})(?:st|nd|rd|th)?\s+(?<month>{Months}))\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public async Task<bool> PrependEntryAsync(
        string tag,
        PostChangeSummary postChanges,
        bool addonCodeChanged,
        IReadOnlyList<string> releaseNotes,
        bool generatedDataChanged,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(changelogPath))
        {
            throw new InvalidOperationException($"Changelog not found: {changelogPath}");
        }

        var content = await File.ReadAllTextAsync(changelogPath, cancellationToken);
        var newline = content.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = content.Split(["\r\n", "\n"], StringSplitOptions.None);
        var headingIndex = Array.FindIndex(lines, line => line.Equals("# Changelog", StringComparison.Ordinal));

        var prefixLines = headingIndex >= 0
            ? lines.Take(headingIndex + 1).ToList()
            : [];

        var restIndex = headingIndex >= 0 ? headingIndex + 1 : 0;
        while (restIndex < lines.Length && string.IsNullOrWhiteSpace(lines[restIndex]))
        {
            restIndex++;
        }

        var entryLines = BuildEntryLines(tag, postChanges, addonCodeChanged, releaseNotes, generatedDataChanged);
        var updatedLines = new List<string>(lines.Length + entryLines.Count + 2);
        updatedLines.AddRange(prefixLines);
        if (updatedLines.Count > 0)
        {
            updatedLines.Add(string.Empty);
        }

        updatedLines.AddRange(entryLines);

        if (restIndex < lines.Length)
        {
            updatedLines.Add(string.Empty);
            updatedLines.AddRange(lines.Skip(restIndex));
        }

        var updatedContent = string.Join(newline, updatedLines) + newline;
        await File.WriteAllTextAsync(changelogPath, updatedContent, new UTF8Encoding(false), cancellationToken);

        var latestContent = string.Join(newline, entryLines) + newline;
        await File.WriteAllTextAsync(latestChangelogPath, latestContent, new UTF8Encoding(false), cancellationToken);
        return true;
    }

    private static List<string> BuildEntryLines(
        string tag,
        PostChangeSummary postChanges,
        bool addonCodeChanged,
        IReadOnlyList<string> releaseNotes,
        bool generatedDataChanged)
    {
        var lines = new List<string> { $"## {tag}" };

        if (addonCodeChanged)
        {
            lines.AddRange(releaseNotes.Count > 0 ? releaseNotes : ["- The addon itself was updated."]);
        }

        AppendPostChangeLines(lines, "New", postChanges.AddedPosts);
        AppendPostChangeLines(lines, "Updated", postChanges.ModifiedPosts);

        var removedCount = postChanges.RemovedPosts.Count;
        if (removedCount > 0)
        {
            lines.Add($"- Removed {removedCount} old post{(removedCount == 1 ? string.Empty : "s")}.");
        }

        if (lines.Count == 1)
        {
            lines.Add(generatedDataChanged
                ? "- Updated bundled blue post data."
                : "- Updated addon release files.");
        }

        return lines;
    }

    private static void AppendPostChangeLines(
        List<string> lines,
        string label,
        IReadOnlyList<PostSummary> posts)
    {
        var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var listedTitles = 0;
        var hiddenTitles = 0;

        foreach (var post in posts)
        {
            var title = GetDisplayTitle(post);
            if (!seenTitles.Add(GetTitleKey(title)))
            {
                continue;
            }

            if (listedTitles < MaxListedTitles)
            {
                lines.Add($"- {label} post: {title}");
                listedTitles++;
                continue;
            }

            hiddenTitles++;
        }

        if (hiddenTitles > 0)
        {
            lines.Add($"- {hiddenTitles} more {label.ToLowerInvariant()} post{(hiddenTitles == 1 ? string.Empty : "s")}.");
        }
    }

    private static string GetDisplayTitle(PostSummary post)
    {
        var title = GetMarkdownText(post.Title);
        return title.Length > 0 ? title : post.Id;
    }

    private static string GetTitleKey(string title) =>
        DateRegex.Replace(title, match => $"{match.Groups["month"].Value} {int.Parse(match.Groups["day"].Value)}");

    private static string GetMarkdownText(string value)
    {
        var decoded = WebUtility.HtmlDecode(value) ?? string.Empty;
        decoded = decoded.Replace('\u00a0', ' ');
        return string.Join(' ', decoded.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
