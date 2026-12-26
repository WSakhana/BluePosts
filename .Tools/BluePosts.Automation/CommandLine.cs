namespace BluePosts.Automation;

internal static class CommandLine
{
    private const string DefaultFeedUrl = "https://www.bluetracker.gg/rss/wow/";
    private const string DefaultRepoUrl = "https://github.com/WSakhana/BluePosts.git";

    public static string HelpText =>
        """
        BluePosts.Automation

        Commands:
          collect     Collect new and updated blue posts into a local store, then optionally publish them.
          pipeline    Rebuild addon data from collected posts, update changelogs, commit, tag, and push.
          build-data  Rebuild BluePosts_Data.lua and Media/Posts only.
          help        Show this help.

        collect options:
          --store-path <path>            Local store. With --publish, a clone of the source branch.
          --retention-days <n>           Remove posts published more than n days ago. 0 keeps everything. Default: 0.
          --feed-url <url>               RSS feed used to discover posts.
          --publish                      Pull, commit, and push the store, then start the release workflow.
          --repo-url <url>               GitHub repository that holds the source branch and the workflow.
          --branch <name>                Source branch. Default: source.
          --workflow <file>              Workflow started after a push. Default: blueposts-automation.yml.
          --github-account <name>        GitHub CLI account whose token is used. Default: WSakhana.
          --github-token <value>         GitHub token to use instead of the saved ones.
          --credential <name>            Windows credential that holds a token limited to the repository, used before
                                         the GitHub CLI one. Default: BluePosts-Collector.
          --log-folder <path>            Write output to daily log files instead of the console.

        pipeline options:
          --repo-root <path>             Addon checkout to release from.
          --source-path <path>           Folder that contains the collected posts.
          --github-token <value>         Optional GitHub token used for authenticated HTTPS git operations.
          --remote <name>                Git remote name. Default: origin.
          --branch <name>                Branch to push.
          --version <x.y.z>              Explicit release version. If omitted, the version is auto-incremented.
          --version-bump <kind>          major, minor, or patch. Default: patch.
          --dry-run                      Build and resolve the version without git commit, tag, or push.
          --stable                       Release addon code changes as stable. Without it they get a -beta tag.
          --allow-dirty                  Skip the clean working tree guard.

        build-data options:
          --source-path <path>           Folder that contains the collected posts.
          --output-path <path>           Destination Lua data file. Default: <repo-root>/BluePosts_Data.lua.
          --media-root <path>            Destination generated media folder. Default: <repo-root>/Media/Posts.

        Environment variables:
          BLUEPOSTS_STORE_PATH
          BLUEPOSTS_RETENTION_DAYS
          BLUEPOSTS_REPO_ROOT
          BLUEPOSTS_REPO_URL
          BLUEPOSTS_GITHUB_TOKEN
          BLUEPOSTS_SOURCE_PATH
          BLUEPOSTS_GIT_REMOTE
          BLUEPOSTS_GIT_BRANCH
          BLUEPOSTS_VERSION
          BLUEPOSTS_VERSION_BUMP
        """;

    public static Command Parse(string[] args)
    {
        if (args.Length == 0)
        {
            return BuildPipelineCommand(Array.Empty<string>());
        }

        if (IsHelpToken(args[0]))
        {
            return new HelpCommand();
        }

        var commandName = args[0].StartsWith("--", StringComparison.Ordinal) ? "pipeline" : args[0].ToLowerInvariant();
        var optionArgs = commandName == "pipeline" && args[0].StartsWith("--", StringComparison.Ordinal)
            ? args
            : args.Skip(1).ToArray();

        return commandName switch
        {
            "collect" => BuildCollectCommand(optionArgs),
            "pipeline" => BuildPipelineCommand(optionArgs),
            "build-data" => BuildBuildDataCommand(optionArgs),
            "help" => new HelpCommand(),
            _ => throw new CliException($"Unknown command '{commandName}'.")
        };
    }

    private static Command BuildCollectCommand(string[] args)
    {
        var options = ParseOptions(args);
        if (HasHelp(options))
        {
            return new HelpCommand();
        }

        var retentionValue = GetOption(options, "retention-days", "BLUEPOSTS_RETENTION_DAYS") ?? "0";
        if (!int.TryParse(retentionValue, out var retentionDays) || retentionDays < 0)
        {
            throw new CliException($"Invalid retention '{retentionValue}'. Use a number of days, or 0 to keep everything.");
        }

        return new CollectCommand(new CollectOptions(
            StorePath: Path.GetFullPath(GetRequiredOption(options, "store-path", "BLUEPOSTS_STORE_PATH")),
            FeedUrl: GetOption(options, "feed-url", null) ?? DefaultFeedUrl,
            RetentionDays: retentionDays,
            Publish: options.ContainsKey("publish"),
            RepoUrl: GetOption(options, "repo-url", "BLUEPOSTS_REPO_URL") ?? DefaultRepoUrl,
            BranchName: GetOption(options, "branch", null) ?? "source",
            WorkflowFile: GetOption(options, "workflow", null) ?? "blueposts-automation.yml",
            GithubAccount: GetOption(options, "github-account", null) ?? "WSakhana",
            GithubToken: GetOption(options, "github-token", "BLUEPOSTS_GITHUB_TOKEN"),
            CredentialName: GetOption(options, "credential", null) ?? "BluePosts-Collector",
            LogFolder: GetPathOption(options, "log-folder", null)));
    }

    private static Command BuildPipelineCommand(string[] args)
    {
        var options = ParseOptions(args);
        if (HasHelp(options))
        {
            return new HelpCommand();
        }

        var repoRoot = GetPathOption(options, "repo-root", "BLUEPOSTS_REPO_ROOT") ?? FindDefaultRepoRoot();
        var sourcePath = GetRequiredOption(options, "source-path", "BLUEPOSTS_SOURCE_PATH");

        var resolvedRepoRoot = Path.GetFullPath(repoRoot);
        var outputPath = GetPathOption(options, "output-path", null)
            ?? Path.Combine(resolvedRepoRoot, "BluePosts_Data.lua");
        var mediaRoot = GetPathOption(options, "media-root", null)
            ?? Path.Combine(resolvedRepoRoot, "Media", "Posts");
        var remoteName = GetOption(options, "remote", "BLUEPOSTS_GIT_REMOTE") ?? "origin";
        var branchName = GetOption(options, "branch", "BLUEPOSTS_GIT_BRANCH");
        var version = GetOption(options, "version", "BLUEPOSTS_VERSION");
        var versionBump = (GetOption(options, "version-bump", "BLUEPOSTS_VERSION_BUMP") ?? "patch").ToLowerInvariant();
        var githubToken = GetOption(options, "github-token", "BLUEPOSTS_GITHUB_TOKEN");

        return new PipelineCommand(new PipelineOptions(
            RepoRoot: resolvedRepoRoot,
            GithubToken: githubToken,
            SourcePath: Path.GetFullPath(sourcePath),
            OutputPath: Path.GetFullPath(outputPath),
            MediaRoot: Path.GetFullPath(mediaRoot),
            RemoteName: remoteName,
            BranchName: branchName,
            Version: version,
            VersionBump: ParseVersionBump(versionBump),
            DryRun: options.ContainsKey("dry-run"),
            Stable: options.ContainsKey("stable"),
            AllowDirty: options.ContainsKey("allow-dirty")));
    }

    private static Command BuildBuildDataCommand(string[] args)
    {
        var options = ParseOptions(args);
        if (HasHelp(options))
        {
            return new HelpCommand();
        }

        var repoRoot = GetPathOption(options, "repo-root", "BLUEPOSTS_REPO_ROOT") ?? FindDefaultRepoRoot();
        var resolvedRepoRoot = Path.GetFullPath(repoRoot);
        var sourcePath = GetRequiredOption(options, "source-path", "BLUEPOSTS_SOURCE_PATH");
        var outputPath = GetPathOption(options, "output-path", null)
            ?? Path.Combine(resolvedRepoRoot, "BluePosts_Data.lua");
        var mediaRoot = GetPathOption(options, "media-root", null)
            ?? Path.Combine(resolvedRepoRoot, "Media", "Posts");

        return new BuildDataCommand(new BuildDataOptions(
            Path.GetFullPath(sourcePath),
            Path.GetFullPath(outputPath),
            Path.GetFullPath(mediaRoot)));
    }

    private static Dictionary<string, string?> ParseOptions(string[] args)
    {
        var options = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < args.Length; index++)
        {
            var token = args[index];
            if (!token.StartsWith("--", StringComparison.Ordinal))
            {
                throw new CliException($"Unexpected argument '{token}'.");
            }

            var name = token[2..];
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new CliException("Encountered an empty option name.");
            }

            if (index + 1 < args.Length && !args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                options[name] = args[index + 1];
                index++;
            }
            else
            {
                options[name] = null;
            }
        }

        return options;
    }

    private static bool HasHelp(Dictionary<string, string?> options) =>
        options.ContainsKey("help") || options.ContainsKey("?");

    private static bool IsHelpToken(string token) =>
        string.Equals(token, "help", StringComparison.OrdinalIgnoreCase)
        || string.Equals(token, "--help", StringComparison.OrdinalIgnoreCase)
        || string.Equals(token, "-h", StringComparison.OrdinalIgnoreCase)
        || string.Equals(token, "/?", StringComparison.OrdinalIgnoreCase);

    private static string GetRequiredOption(Dictionary<string, string?> options, string optionName, string? environmentName)
    {
        var value = GetOption(options, optionName, environmentName);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new CliException($"Missing required option --{optionName}.");
        }

        return value;
    }

    private static string? GetPathOption(Dictionary<string, string?> options, string optionName, string? environmentName)
    {
        var value = GetOption(options, optionName, environmentName);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string? GetOption(Dictionary<string, string?> options, string optionName, string? environmentName)
    {
        if (options.TryGetValue(optionName, out var value) && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return string.IsNullOrWhiteSpace(environmentName)
            ? null
            : Environment.GetEnvironmentVariable(environmentName);
    }

    private static VersionBump ParseVersionBump(string value) => value switch
    {
        "major" => VersionBump.Major,
        "minor" => VersionBump.Minor,
        "patch" => VersionBump.Patch,
        _ => throw new CliException($"Unsupported version bump '{value}'. Use major, minor, or patch.")
    };

    private static string FindDefaultRepoRoot()
    {
        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current is not null)
        {
            if (Directory.Exists(Path.Combine(current.FullName, ".git"))
                || File.Exists(Path.Combine(current.FullName, "BluePosts.toc")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        return Directory.GetCurrentDirectory();
    }
}

internal abstract record Command;

internal sealed record HelpCommand : Command;

internal sealed record BuildDataCommand(BuildDataOptions Options) : Command;

internal sealed record CollectCommand(CollectOptions Options) : Command;

internal sealed record PipelineCommand(PipelineOptions Options) : Command;

internal sealed record BuildDataOptions(string SourcePath, string OutputPath, string MediaRoot);

internal sealed record CollectOptions(
    string StorePath,
    string FeedUrl,
    int RetentionDays,
    bool Publish,
    string RepoUrl,
    string BranchName,
    string WorkflowFile,
    string GithubAccount,
    string? GithubToken,
    string CredentialName,
    string? LogFolder);

internal sealed record PipelineOptions(
    string RepoRoot,
    string? GithubToken,
    string SourcePath,
    string OutputPath,
    string MediaRoot,
    string RemoteName,
    string? BranchName,
    string? Version,
    VersionBump VersionBump,
    bool DryRun,
    bool Stable,
    bool AllowDirty);

internal enum VersionBump
{
    Major,
    Minor,
    Patch
}

internal sealed class CliException(string message) : Exception(message);