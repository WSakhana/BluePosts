using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace BluePosts.Automation;

/// <summary>
/// Collects new and updated posts into the store and, when publishing, pushes them and starts the release workflow.
/// </summary>
internal sealed class CollectRunner(CollectOptions options)
{
    private const string RemoteName = "origin";
    private string? githubToken;

    /// <returns>True when every feed item was handled.</returns>
    public async Task<bool> RunAsync(CancellationToken cancellationToken)
    {
        if (options.Publish)
        {
            githubToken = options.GithubToken
                ?? WindowsCredential.Read(options.CredentialName)
                ?? await GitHubCli.GetTokenAsync(options.GithubAccount, cancellationToken);
        }

        var git = new GitClient(options.StorePath, githubToken);
        if (options.Publish)
        {
            await git.EnsureRepositoryAsync(options.RepoUrl, options.BranchName, cancellationToken);
            await git.PullAsync(RemoteName, options.BranchName, cancellationToken);
        }

        var store = new SourceStore(options.StorePath);
        using var fetcher = new PostFetcher();

        var feed = await fetcher.ReadFeedAsync(options.FeedUrl, cancellationToken);
        if (feed.Count == 0)
        {
            throw new InvalidDataException("The feed returned no usable item. Its format may have changed.");
        }

        var pending = feed.Where(item => !store.IsCollected(item)).OrderBy(item => item.Published).ToList();
        Console.WriteLine($"[collect] {feed.Count} feed item(s), {pending.Count} to collect");

        var counts = new Dictionary<SaveResult, int>();
        var failures = 0;
        foreach (var item in pending)
        {
            try
            {
                var post = await fetcher.FetchAsync(item, cancellationToken);
                var result = await store.SaveAsync(post, fetcher.DownloadImageAsync, cancellationToken);
                counts[result] = counts.GetValueOrDefault(result) + 1;
                Console.WriteLine($"[collect] {result}: {post.Title} - {post.Category}");
                store.MarkCollected(item);
            }
            catch (HttpRequestException exception) when (PostFetcher.IsGone(exception))
            {
                Console.WriteLine($"[collect] No longer online, ignored: {item.Link}");
                store.MarkCollected(item);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Left out of the state on purpose: the next run tries this post again.
                failures++;
                Console.Error.WriteLine($"[collect] Failed, will retry next run: {item.Link} - {exception.Message}");
            }
        }

        var removed = store.Prune(options.RetentionDays);
        store.SaveState();

        var summary = $"{counts.GetValueOrDefault(SaveResult.Added)} added, {counts.GetValueOrDefault(SaveResult.Updated)} updated, {removed} removed";
        Console.WriteLine($"[collect] {summary}, {failures} failed");

        if (options.Publish)
        {
            await PublishAsync(git, summary, cancellationToken);
        }

        return failures == 0;
    }

    private async Task PublishAsync(GitClient git, string summary, CancellationToken cancellationToken)
    {
        // Survives a failed push or dispatch, so the next run finishes the job even if it finds nothing new.
        var pendingMarker = Path.Combine(options.StorePath, ".git", "release-pending");

        if ((await git.GetStatusAsync([], cancellationToken)).Count > 0)
        {
            await git.AddAsync(["."], cancellationToken);
            await git.CommitAsync($"source: {summary}", cancellationToken);
            await File.WriteAllTextAsync(pendingMarker, summary, cancellationToken);
        }

        if (!File.Exists(pendingMarker))
        {
            return;
        }

        await git.PushAsync(RemoteName, options.BranchName, cancellationToken);
        await StartReleaseWorkflowAsync(cancellationToken);
        File.Delete(pendingMarker);
    }

    private async Task StartReleaseWorkflowAsync(CancellationToken cancellationToken)
    {
        var repository = new Uri(options.RepoUrl).AbsolutePath.Trim('/');
        repository = repository.EndsWith(".git", StringComparison.Ordinal) ? repository[..^4] : repository;

        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("PostCollector/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", githubToken);

        using var response = await client.PostAsJsonAsync(
            $"https://api.github.com/repos/{repository}/actions/workflows/{options.WorkflowFile}/dispatches",
            new { @ref = "main" },
            cancellationToken);
        response.EnsureSuccessStatusCode();
        Console.WriteLine($"[collect] Started {options.WorkflowFile} on {repository}");
    }
}
