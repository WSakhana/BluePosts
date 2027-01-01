using System.Diagnostics;

namespace BluePosts.Automation;

internal sealed class PipelineRunner(BuildDataRunner buildDataRunner)
{
    private static readonly HashSet<string> CodeExtensions = new(StringComparer.OrdinalIgnoreCase) { ".lua", ".toc", ".xml" };

    public async Task RunAsync(PipelineOptions options, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.RepoRoot))
        {
            throw new InvalidOperationException("Repository root is required.");
        }

        Console.WriteLine("[pipeline] Starting BluePosts automation pipeline");
        Console.WriteLine($"[pipeline] Repository root: {options.RepoRoot}");
        Console.WriteLine($"[pipeline] Collected posts: {options.SourcePath}");
        Console.WriteLine($"[pipeline] Generated data output: {options.OutputPath}");

        var git = new GitClient(options.RepoRoot, options.GithubToken);
        if (!options.AllowDirty)
        {
            await RunStepAsync("Validating clean working tree", () => git.EnsureCleanWorkingTreeAsync(cancellationToken));
        }

        var buildResult = await RunStepAsync("Rebuilding addon data", () => buildDataRunner.RunAsync(
            new BuildDataOptions(options.SourcePath, options.OutputPath, options.MediaRoot),
            cancellationToken));
        Console.WriteLine($"[pipeline] Generated {buildResult.PostCount} post(s) -> {buildResult.OutputPath}");
        Console.WriteLine($"[pipeline] Refreshed media assets in {buildResult.MediaRoot}");

        var changedPaths = ParseStatusPaths(await git.GetStatusAsync(Array.Empty<string>(), cancellationToken));
        var generatedChangePaths = changedPaths
            .Where(IsGeneratedContentPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var uncommittedCode = FilterAddonCode(changedPaths);

        var tags = await git.GetRemoteTagsAsync(options.RemoteName, cancellationToken);
        var codeSinceStable = await GetCodeChangesAsync(git, options, FindLatestTag(tags, includeBeta: false), uncommittedCode, cancellationToken);
        var codeSinceLatest = await GetCodeChangesAsync(git, options, FindLatestTag(tags, includeBeta: true), uncommittedCode, cancellationToken);

        // Code nobody approved yet only goes to beta testers. Running with --stable is the approval.
        var isBetaRelease = codeSinceStable.Count > 0 && !options.Stable;
        var hasNewCode = (isBetaRelease ? codeSinceLatest : codeSinceStable).Count > 0;

        // Expired posts leave with the next real update: players have no use for a release that only removes posts.
        var changes = buildResult.PostChanges;
        var onlyRemovesPosts = changes.RemovedPosts.Count > 0 && changes.AddedPosts.Count == 0 && changes.ModifiedPosts.Count == 0;
        if (!hasNewCode && (generatedChangePaths.Count == 0 || onlyRemovesPosts))
        {
            Console.WriteLine(onlyRemovesPosts
                ? $"[pipeline] Only {changes.RemovedPosts.Count} expired post(s) to remove. Waiting for the next update to release that."
                : "[pipeline] No new posts and no new addon code. Nothing to release.");
            return;
        }

        if (generatedChangePaths.Count > 0)
        {
            Console.WriteLine($"[pipeline] Detected {generatedChangePaths.Count} generated change(s):");
            foreach (var generatedChangePath in generatedChangePaths)
            {
                Console.WriteLine($"[pipeline]   {generatedChangePath}");
            }
        }

        if (codeSinceStable.Count > 0)
        {
            Console.WriteLine(isBetaRelease
                ? $"[pipeline] {codeSinceStable.Count} addon code file(s) changed since the last stable release. This will be a beta until the workflow runs with 'stable':"
                : $"[pipeline] Releasing {codeSinceStable.Count} approved addon code file(s) as stable:");
            foreach (var path in codeSinceStable)
            {
                Console.WriteLine($"[pipeline]   {path}");
            }
        }

        var version = ResolveVersion(options, tags);
        Console.WriteLine($"[pipeline] Resolved release version: {version}");

        var tagName = BuildTagName(version, isBetaRelease);
        var commitMessage = isBetaRelease
            ? $"chore: prepare blueposts beta {tagName}"
            : codeSinceStable.Count > 0
                ? $"chore: release blueposts {tagName}"
                : $"chore: refresh blueposts data for {tagName}";

        var filesToCommit = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (generatedChangePaths.Count > 0)
        {
            filesToCommit.Add("BluePosts_Data.lua");
            filesToCommit.Add("Media/Posts");
        }

        filesToCommit.UnionWith(uncommittedCode);

        if (buildResult.PostChanges.HasVisibleChanges)
        {
            Console.WriteLine($"[pipeline] Post change summary: {buildResult.PostChanges.AddedPosts.Count} added, {buildResult.PostChanges.ModifiedPosts.Count} modified, {buildResult.PostChanges.RemovedPosts.Count} removed.");
        }
        else
        {
            Console.WriteLine(generatedChangePaths.Count > 0
                ? "[pipeline] No added/modified/removed blue posts detected. Writing fallback changelog notes."
                : "[pipeline] No blue post content diff detected. Writing changelog notes for the addon code changes.");
        }

        var releaseNotesFile = new ReleaseNotesFile(options.RepoRoot);
        var releaseNotes = codeSinceStable.Count > 0
            ? await releaseNotesFile.ReadAsync(isBetaRelease, cancellationToken)
            : [];
        if (codeSinceStable.Count > 0 && releaseNotes.Count == 0)
        {
            // GitHub shows this on the page of the workflow run.
            Console.WriteLine($"::warning title=No notes for players::{ReleaseNotesFile.FileName} is empty, so the changelog only says that the addon was updated.");
        }

        var changelogUpdated = await RunStepAsync("Updating changelogs", () =>
            new ChangelogUpdater(
                    Path.Combine(options.RepoRoot, "CHANGELOG.md"),
                    Path.Combine(options.RepoRoot, "LATEST_CHANGELOG.md"))
                .PrependEntryAsync(tagName, buildResult.PostChanges, codeSinceStable.Count > 0, releaseNotes, generatedChangePaths.Count > 0, cancellationToken));

        if (changelogUpdated)
        {
            filesToCommit.Add("CHANGELOG.md");
            filesToCommit.Add("LATEST_CHANGELOG.md");
            Console.WriteLine("[pipeline] Updated changelogs: CHANGELOG.md, LATEST_CHANGELOG.md");
        }

        if (releaseNotes.Count > 0 && !isBetaRelease)
        {
            await releaseNotesFile.ClearAsync(cancellationToken);
            filesToCommit.Add(ReleaseNotesFile.FileName);
        }

        if (options.DryRun)
        {
            Console.WriteLine("[pipeline] Dry run enabled. Skipping commit, tag, and push.");
            return;
        }

        await RunStepAsync($"Creating git commit '{commitMessage}' and tag '{tagName}'", async () =>
        {
            await git.AddAsync(filesToCommit.OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToList(), cancellationToken);
            await git.CommitAsync(commitMessage, cancellationToken);
            await git.TagAsync(tagName, tagName, cancellationToken);
        });

        await RunStepAsync("Pushing commit and tag", () =>
            git.PushWithTagAsync(options.RemoteName, options.BranchName, tagName, cancellationToken));

        Console.WriteLine("[pipeline] Pipeline completed successfully.");
    }

    private static async Task RunStepAsync(string description, Func<Task> action)
    {
        await RunStepAsync(description, async () =>
        {
            await action();
            return true;
        });
    }

    private static async Task<T> RunStepAsync<T>(string description, Func<Task<T>> action)
    {
        Console.WriteLine($"[pipeline] Starting: {description}");
        var stopwatch = Stopwatch.StartNew();
        var result = await action();
        Console.WriteLine($"[pipeline] Completed: {description} ({FormatElapsed(stopwatch.Elapsed)})");
        return result;
    }

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalMinutes >= 1
            ? elapsed.ToString(@"m\:ss")
            : $"{elapsed.TotalSeconds:F1}s";

    private static async Task<List<string>> GetCodeChangesAsync(
        GitClient git,
        PipelineOptions options,
        string? tagName,
        IReadOnlyList<string> uncommittedCode,
        CancellationToken cancellationToken)
    {
        var paths = tagName is null
            ? []
            : await git.GetPathsChangedSinceTagAsync(options.RemoteName, tagName, cancellationToken);
        return FilterAddonCode(paths.Concat(uncommittedCode));
    }

    private static List<string> FilterAddonCode(IEnumerable<string> paths) => paths
        .Where(IsAddonCodePath)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
        .ToList();

    private static string? FindLatestTag(IEnumerable<string> tags, bool includeBeta) => tags
        .Select(tag => (Name: tag, Version: NormalizeTag(tag), IsBeta: tag.Contains('-', StringComparison.Ordinal)))
        .Where(tag => tag.Version is not null && (includeBeta || !tag.IsBeta))
        .OrderByDescending(tag => tag.Version!.Value)
        .ThenBy(tag => tag.IsBeta)
        .Select(tag => tag.Name)
        .FirstOrDefault();

    private static SemanticVersion ResolveVersion(PipelineOptions options, IReadOnlyList<string> tags)
    {
        if (!string.IsNullOrWhiteSpace(options.Version))
        {
            return SemanticVersion.Parse(StripTagSuffix(options.Version));
        }

        var knownVersions = tags
            .Select(NormalizeTag)
            .Where(version => version is not null)
            .Select(version => version!.Value)
            .ToList();

        var current = knownVersions.Count == 0 ? new SemanticVersion(1, 0, 0) : knownVersions.Max();
        return current.Increment(options.VersionBump);
    }

    private static SemanticVersion? NormalizeTag(string tag) =>
        SemanticVersion.TryParse(StripTagSuffix(tag), out var version) ? version : null;

    private static string BuildTagName(SemanticVersion version, bool isBetaRelease) =>
        isBetaRelease ? $"{version}-beta" : version.ToString();

    private static string StripTagSuffix(string tag)
    {
        var separatorIndex = tag.IndexOf('-', StringComparison.Ordinal);
        return separatorIndex >= 0 ? tag[..separatorIndex] : tag;
    }

    private static List<string> ParseStatusPaths(IReadOnlyList<string> statusLines)
    {
        var paths = new List<string>(statusLines.Count);
        foreach (var statusLine in statusLines)
        {
            var pathStartIndex = statusLine.Length > 2 && statusLine[2] == ' '
                ? 3
                : statusLine.Length > 1 && statusLine[1] == ' '
                    ? 2
                    : -1;

            if (pathStartIndex < 0 || statusLine.Length <= pathStartIndex)
            {
                continue;
            }

            var path = statusLine[pathStartIndex..].Trim();
            var renameSeparatorIndex = path.IndexOf(" -> ", StringComparison.Ordinal);
            if (renameSeparatorIndex >= 0)
            {
                path = path[(renameSeparatorIndex + 4)..];
            }

            if (path.Length == 0)
            {
                continue;
            }

            paths.Add(path.Replace('\\', '/'));
        }

        return paths;
    }

    private static bool IsGeneratedContentPath(string path) =>
        path.Equals("BluePosts_Data.lua", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("Media/Posts/", StringComparison.OrdinalIgnoreCase);

    private static bool IsAddonCodePath(string path)
    {
        if (!CodeExtensions.Contains(Path.GetExtension(path))
            || path.Equals("BluePosts_Data.lua", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return path
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .All(segment => !segment.StartsWith(".", StringComparison.Ordinal));
    }
}
