using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using SixLabors.ImageSharp;

namespace BluePosts.Automation;

/// <summary>
/// Local copy of the collected posts: one folder per post under posts/, plus the feed state.
/// </summary>
internal sealed partial class SourceStore
{
    private const string TemporaryPrefix = ".tmp-";
    private static readonly TimeSpan FeedStateLifetime = TimeSpan.FromDays(60);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly string postsPath;
    private readonly string statePath;
    private readonly SortedDictionary<string, DateTimeOffset> feedState;

    public SourceStore(string rootPath)
    {
        postsPath = Path.Combine(rootPath, "posts");
        statePath = Path.Combine(rootPath, "state.json");
        Directory.CreateDirectory(postsPath);

        foreach (var leftover in Directory.GetDirectories(postsPath, TemporaryPrefix + "*"))
        {
            Directory.Delete(leftover, true);
        }

        feedState = File.Exists(statePath)
            ? JsonSerializer.Deserialize<SortedDictionary<string, DateTimeOffset>>(File.ReadAllText(statePath)) ?? []
            : [];
    }

    /// <summary>A post is collected again whenever the feed republishes it with a new date.</summary>
    public bool IsCollected(FeedItem item) => feedState.TryGetValue(item.Link, out var published) && published == item.Published;

    public void MarkCollected(FeedItem item) => feedState[item.Link] = item.Published;

    public async Task<SaveResult> SaveAsync(
        FetchedPost post,
        Func<string, DateTimeOffset, CancellationToken, Task<byte[]?>> downloadImage,
        CancellationToken cancellationToken)
    {
        var previous = ReadPosts()
            .Where(stored => IsSameSource(stored.Metadata, post))
            .OrderByDescending(stored => stored.Metadata.ExportedAt)
            .ToList();
        if (previous.Count == 1 && IsSameContent(previous[0], post))
        {
            return SaveResult.Unchanged;
        }

        // Keep the key of a renamed post, so the release reports an update instead of a removal and an addition.
        var postKey = previous.Count > 0 ? previous[0].Metadata.PostKey : GetPostKey(post.SourceUrl);
        var folderName = GetFolderName(post, postKey);
        var temporaryPath = Path.Combine(postsPath, TemporaryPrefix + postKey);
        Directory.CreateDirectory(temporaryPath);

        var images = new SortedDictionary<string, SourceImage>(StringComparer.Ordinal);
        for (var index = 0; index < post.ImageUrls.Count; index++)
        {
            var fileName = PostFetcher.GetImageFileName(index + 1);
            var bytes = await downloadImage(post.ImageUrls[index], post.Item.Published, cancellationToken);
            if (bytes is null)
            {
                Console.WriteLine($"[collect] Image unavailable, skipped: {folderName}/{fileName}");
                continue;
            }

            try
            {
                using var stream = new MemoryStream(bytes);
                var image = ImageConverter.ConvertToJpeg(stream, Path.Combine(temporaryPath, fileName));
                images[fileName] = new SourceImage(image.Width, image.Height, image.U, image.V);
            }
            catch (ImageFormatException exception)
            {
                Console.WriteLine($"[collect] Unsupported image, skipped: {folderName}/{fileName} ({exception.Message})");
            }
        }

        var metadata = new StoredMetadata(
            post.Title, folderName, postKey, post.SourceUrl, post.Item.Link, post.Category,
            post.ImageUrls.Count, post.Item.Published, DateTimeOffset.UtcNow, images);
        await File.WriteAllTextAsync(Path.Combine(temporaryPath, "index.html"), post.Html, cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(temporaryPath, "metadata.json"), JsonSerializer.Serialize(metadata, JsonOptions), cancellationToken);

        // The folder is only swapped in once complete, so an interrupted run never leaves a partial post behind.
        foreach (var stored in previous)
        {
            Directory.Delete(stored.FolderPath, true);
        }

        Directory.Move(temporaryPath, Path.Combine(postsPath, folderName));
        return previous.Count == 0 ? SaveResult.Added : SaveResult.Updated;
    }

    /// <summary>Removes expired posts and older posts superseded by one with the same title and category.</summary>
    public int Prune(int retentionDays)
    {
        var cutoff = DateTimeOffset.UtcNow.AddDays(-retentionDays);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var removed = 0;

        foreach (var stored in ReadPosts().OrderByDescending(stored => stored.Metadata.ExportedAt))
        {
            var isDuplicate = !seen.Add($"{stored.Metadata.Title}\n{stored.Metadata.Category}");
            // Counted from publication, so posts collected late, or all at once, do not expire together.
            var isExpired = retentionDays > 0 && (stored.Metadata.PublishedAt ?? stored.Metadata.ExportedAt) < cutoff;
            if (!isDuplicate && !isExpired)
            {
                continue;
            }

            Console.WriteLine($"[collect] Removing {(isExpired ? "expired" : "superseded")} post: {Path.GetFileName(stored.FolderPath)}");
            Directory.Delete(stored.FolderPath, true);
            removed++;
        }

        return removed;
    }

    public void SaveState()
    {
        var cutoff = DateTimeOffset.UtcNow - FeedStateLifetime;
        foreach (var link in feedState.Where(entry => entry.Value < cutoff).Select(entry => entry.Key).ToList())
        {
            feedState.Remove(link);
        }

        File.WriteAllText(statePath, JsonSerializer.Serialize(feedState, JsonOptions) + "\n");
    }

    private IEnumerable<StoredPost> ReadPosts()
    {
        foreach (var folderPath in Directory.GetDirectories(postsPath))
        {
            var metadataPath = Path.Combine(folderPath, "metadata.json");
            if (File.Exists(metadataPath)
                && JsonSerializer.Deserialize<StoredMetadata>(File.ReadAllText(metadataPath)) is { } metadata)
            {
                yield return new StoredPost(folderPath, metadata);
            }
        }
    }

    // Compare the words rather than the markup, so a cosmetic markup change does not republish an unchanged post.
    private static bool IsSameContent(StoredPost stored, FetchedPost post)
    {
        var htmlPath = Path.Combine(stored.FolderPath, "index.html");
        return stored.Metadata.Title == post.Title
            && stored.Metadata.ImageCount == post.ImageUrls.Count
            && File.Exists(htmlPath)
            && GetComparableText(File.ReadAllText(htmlPath)) == GetComparableText(post.Html);
    }

    private static string GetComparableText(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return WhitespaceRegex().Replace(HtmlEntity.DeEntitize(document.DocumentNode.InnerText), string.Empty);
    }

    // Blizzard reuses one news article for every daily hotfix list, with a new slug and date each time, and those are
    // separate posts. A new slug with an unchanged date only means the article was renamed.
    private static bool IsSameSource(StoredMetadata stored, FetchedPost post)
    {
        if (stored.SourceUrl == post.SourceUrl)
        {
            return true;
        }

        var storedArticle = NewsArticleRegex().Match(stored.SourceUrl);
        var article = NewsArticleRegex().Match(post.SourceUrl);
        return storedArticle.Success
            && article.Success
            && storedArticle.Value == article.Value
            && stored.PublishedAt == post.Item.Published;
    }

    private static string GetFolderName(FetchedPost post, string postKey)
    {
        var slug = Slugify(post.Title);
        return $"{post.Item.Published.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}-{slug[..Math.Min(70, slug.Length)]}-{postKey}";
    }

    private static string Slugify(string value)
    {
        var slug = NonSlugRegex().Replace(value.ToLowerInvariant().Trim(), string.Empty);
        slug = RepeatedDashRegex().Replace(WhitespaceRegex().Replace(slug, "-"), "-").Trim('-');
        return slug.Length == 0 ? "untitled" : slug;
    }

    /// <summary>
    /// Same hash the previous n8n workflow used. Post keys identify posts across releases, so it must not change.
    /// </summary>
    internal static string GetPostKey(string sourceUrl)
    {
        unchecked
        {
            var h1 = 0xdeadbeef ^ (uint)sourceUrl.Length;
            var h2 = 0x41c6ce57 ^ (uint)sourceUrl.Length;
            foreach (var character in sourceUrl)
            {
                h1 = (h1 ^ character) * 2654435761;
                h2 = (h2 ^ character) * 1597334677;
            }

            h1 = ((h1 ^ (h1 >> 16)) * 2246822507) ^ ((h2 ^ (h2 >> 13)) * 3266489909);
            h2 = ((h2 ^ (h2 >> 16)) * 2246822507) ^ ((h1 ^ (h1 >> 13)) * 3266489909);
            var hash = h2.ToString("x", CultureInfo.InvariantCulture) + h1.ToString("x", CultureInfo.InvariantCulture);
            return hash[..Math.Min(10, hash.Length)];
        }
    }

    [GeneratedRegex(@"[^\p{L}\p{N}\s-]")]
    private static partial Regex NonSlugRegex();

    [GeneratedRegex(@"^https://news\.blizzard\.com/[a-z-]+/article/\d+")]
    private static partial Regex NewsArticleRegex();

    [GeneratedRegex("-+")]
    private static partial Regex RepeatedDashRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    private sealed record StoredPost(string FolderPath, StoredMetadata Metadata);
}

internal enum SaveResult
{
    Unchanged,
    Added,
    Updated
}

internal sealed record StoredMetadata(
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("folder_name")] string FolderName,
    [property: JsonPropertyName("post_key")] string PostKey,
    [property: JsonPropertyName("source_url")] string SourceUrl,
    [property: JsonPropertyName("rss_feed_link")] string FeedLink,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("image_count")] int ImageCount,
    [property: JsonPropertyName("published_at")] DateTimeOffset? PublishedAt,
    [property: JsonPropertyName("exported_at")] DateTimeOffset ExportedAt,
    [property: JsonPropertyName("images")] IReadOnlyDictionary<string, SourceImage> Images);
