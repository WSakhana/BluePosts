using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using HtmlAgilityPack;

namespace BluePosts.Automation;

/// <summary>
/// Uses the tracker RSS feed as an index only and reads every post from Blizzard's own forums and news site.
/// </summary>
internal sealed partial class PostFetcher : IDisposable
{
    // News article ids share the feed with forum topic ids but live in a much higher range.
    private const long FirstNewsArticleId = 20_000_000;
    private const int MaxAttempts = 3;
    private const int MaxPageRedirects = 5;
    private const int MaxTopicPages = 30;
    private static readonly TimeSpan RequestSpacing = TimeSpan.FromMilliseconds(500);

    // How long a post waits for an image whose server is failing before it is published without that image.
    private static readonly TimeSpan ImagePatience = TimeSpan.FromHours(24);

    private static readonly HashSet<string> RemovedElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "iframe", "svg", "noscript", "template", "video", "audio"
    };

    private readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(60) };
    private readonly HttpClient imageClient = PublicHttp.CreateClient();
    private readonly Dictionary<string, IReadOnlyDictionary<long, string>> categoriesByRegion = new(StringComparer.Ordinal);

    public PostFetcher()
    {
        client.DefaultRequestHeaders.UserAgent.ParseAdd("PostCollector/1.0");
        imageClient.DefaultRequestHeaders.UserAgent.ParseAdd("PostCollector/1.0");
    }

    public void Dispose()
    {
        client.Dispose();
        imageClient.Dispose();
    }

    public async Task<IReadOnlyList<FeedItem>> ReadFeedAsync(string feedUrl, CancellationToken cancellationToken)
    {
        using var response = await GetAsync(client, feedUrl, cancellationToken);
        var document = XDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var items = new List<FeedItem>();

        foreach (var element in document.Descendants("item"))
        {
            var link = element.Element("link")?.Value.Trim() ?? string.Empty;
            var match = TopicLinkRegex().Match(link);
            if (!match.Success
                || !DateTimeOffset.TryParse(element.Element("pubDate")?.Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var published))
            {
                continue;
            }

            items.Add(new FeedItem(link, match.Groups["region"].Value, long.Parse(match.Groups["id"].Value, CultureInfo.InvariantCulture), published.ToUniversalTime()));
        }

        return items;
    }

    public Task<FetchedPost> FetchAsync(FeedItem item, CancellationToken cancellationToken) =>
        item.Id >= FirstNewsArticleId
            ? FetchNewsAsync(item, cancellationToken)
            : FetchForumTopicAsync(item, cancellationToken);

    /// <summary>Returns null when the image cannot be used, so that one bad image never holds back its post.</summary>
    public async Task<byte[]?> DownloadImageAsync(string url, DateTimeOffset postPublished, CancellationToken cancellationToken)
    {
        if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return DecodeDataUrl(url);
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        try
        {
            using var response = await GetAsync(imageClient, url, cancellationToken);
            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested
            && (!IsTransient(exception, cancellationToken) || DateTimeOffset.UtcNow - postPublished > ImagePatience))
        {
            Console.WriteLine($"[collect] Image refused: {exception.Message}");
            return null;
        }
    }

    private static byte[]? DecodeDataUrl(string url)
    {
        const string marker = ";base64,";
        var start = url.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return null;
        }

        var encoded = url[(start + marker.Length)..];
        var bytes = new byte[encoded.Length];
        return Convert.TryFromBase64String(encoded, bytes, out var length) ? bytes[..length] : null;
    }

    public static bool IsGone(HttpRequestException exception) =>
        exception.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone;

    private async Task<FetchedPost> FetchNewsAsync(FeedItem item, CancellationToken cancellationToken)
    {
        var locale = item.Region == "eu" ? "en-gb" : "en-us";
        using var response = await GetAsync(client, $"https://news.blizzard.com/{locale}/article/{item.Id}", cancellationToken);
        var document = new HtmlDocument();
        document.LoadHtml(await response.Content.ReadAsStringAsync(cancellationToken));

        var body = document.DocumentNode.SelectSingleNode("//section[contains(concat(' ', normalize-space(@class), ' '), ' blog ')]");
        var title = GetText(document.DocumentNode.SelectSingleNode("//h1"));
        if (body is null || title.Length == 0)
        {
            throw new InvalidDataException($"Unexpected news page layout for article {item.Id}.");
        }

        // The redirect target carries the canonical slug, which is what post keys have always been computed from.
        var pageUrl = response.RequestMessage!.RequestUri!;
        return CreatePost(item, title, $"Blogs ({item.Region.ToUpperInvariant()})", pageUrl, body.InnerHtml);
    }

    private async Task<FetchedPost> FetchForumTopicAsync(FeedItem item, CancellationToken cancellationToken)
    {
        var forumRoot = $"https://{item.Region}.forums.blizzard.com/en/wow";
        using var topic = await GetJsonAsync($"{forumRoot}/t/{item.Id}.json", cancellationToken, isTopic: true);

        var root = topic.RootElement;
        var title = root.GetProperty("title").GetString() ?? string.Empty;
        var firstPosts = root.GetProperty("post_stream").GetProperty("posts");
        var html = GetHtml(firstPosts[0]);
        if (!IsFromBlizzard(firstPosts[0]))
        {
            // The feed lists a player's topic because Blizzard answered in it, so the answer comes first.
            var replies = await FindBlizzardRepliesAsync(item, forumRoot, root, cancellationToken);
            html = string.Join("<hr>", replies.Select(reply => $"<h2>Blizzard reply</h2>{reply}").Append($"<h2>Original player post</h2>{html}"));
        }

        var categories = await GetCategoriesAsync(item.Region, forumRoot, cancellationToken);
        var category = categories.GetValueOrDefault(root.GetProperty("category_id").GetInt64(), "Forums");

        return CreatePost(item, title, $"{category} ({item.Region.ToUpperInvariant()})", new Uri($"{forumRoot}/t/{item.Id}/1"), html);
    }

    /// <summary>Reads the topic page by page, up to the reply that made the feed list it.</summary>
    private async Task<IReadOnlyList<string>> FindBlizzardRepliesAsync(FeedItem item, string forumRoot, JsonElement firstPage, CancellationToken cancellationToken)
    {
        var replies = new List<string>();
        var pageCount = (int)Math.Ceiling(firstPage.GetProperty("post_stream").GetProperty("stream").GetArrayLength() / (double)firstPage.GetProperty("chunk_size").GetInt32());

        for (var page = 1; page <= Math.Min(pageCount, MaxTopicPages); page++)
        {
            using var document = page == 1 ? null : await GetJsonAsync($"{forumRoot}/t/{item.Id}.json?page={page}", cancellationToken);
            var posts = (document?.RootElement ?? firstPage).GetProperty("post_stream").GetProperty("posts").EnumerateArray().ToList();
            replies.AddRange(posts.Where(IsFromBlizzard).Select(GetHtml));

            // The feed date is the date of the latest reply, give or take the time the tracker needs to see it.
            if (posts.Count == 0 || posts[^1].GetProperty("created_at").GetDateTimeOffset() > item.Published.AddHours(1))
            {
                break;
            }
        }

        if (replies.Count == 0)
        {
            Console.WriteLine($"[collect] No Blizzard reply found, keeping the player post: {item.Link}");
        }

        return replies;
    }

    private static bool IsFromBlizzard(JsonElement post) => post.TryGetProperty("staff", out var staff) && staff.ValueKind == JsonValueKind.True;

    private static string GetHtml(JsonElement post) => post.GetProperty("cooked").GetString() ?? string.Empty;

    // Only a missing topic means the post is gone; anything else missing is an error to try again.
    private async Task<JsonDocument> GetJsonAsync(string url, CancellationToken cancellationToken, bool isTopic = false)
    {
        try
        {
            using var response = await GetAsync(client, url, cancellationToken);
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        }
        catch (HttpRequestException exception) when (!isTopic && IsGone(exception))
        {
            throw new InvalidDataException(exception.Message, exception);
        }
    }

    private async Task<IReadOnlyDictionary<long, string>> GetCategoriesAsync(string region, string forumRoot, CancellationToken cancellationToken)
    {
        if (categoriesByRegion.TryGetValue(region, out var cached))
        {
            return cached;
        }

        using var site = await GetJsonAsync($"{forumRoot}/site.json", cancellationToken);
        var categories = site.RootElement.GetProperty("categories").EnumerateArray()
            .ToDictionary(category => category.GetProperty("id").GetInt64(), category => category.GetProperty("name").GetString() ?? string.Empty);

        categoriesByRegion[region] = categories;
        return categories;
    }

    private static FetchedPost CreatePost(FeedItem item, string title, string category, Uri sourceUrl, string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        var imageUrls = new List<string>();

        foreach (var node in document.DocumentNode.Descendants().ToList())
        {
            // Lightbox captions, emoji, and the name and avatar above a quote would otherwise show up as noise.
            if (node.NodeType == HtmlNodeType.Comment
                || RemovedElements.Contains(node.Name)
                || (node.Name == "div" && node.HasClass("meta"))
                || (node.Name == "div" && node.HasClass("title") && node.ParentNode?.HasClass("quote") == true)
                || (node.Name == "img" && node.HasClass("emoji")))
            {
                node.Remove();
            }
        }

        foreach (var node in document.DocumentNode.Descendants().Where(node => node.NodeType == HtmlNodeType.Element).ToList())
        {
            var source = node.Name == "img" ? HtmlEntity.DeEntitize(node.GetAttributeValue("src", string.Empty)).Trim() : string.Empty;
            node.Attributes.RemoveAll();
            if (node.Name != "img")
            {
                continue;
            }

            var isDataUrl = source.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
            Uri? imageUrl = null;
            if (source.Length == 0 || (!isDataUrl && !Uri.TryCreate(sourceUrl, source, out imageUrl)))
            {
                node.Remove();
                continue;
            }

            imageUrls.Add(imageUrl?.AbsoluteUri ?? source);
            node.SetAttributeValue("src", GetImageFileName(imageUrls.Count));
        }

        return new FetchedPost(item, title.Trim(), category, sourceUrl.AbsoluteUri, document.DocumentNode.InnerHtml.Trim(), imageUrls);
    }

    public static string GetImageFileName(int index) => $"image-{index}.jpg";

    private static string GetText(HtmlNode? node) =>
        node is null ? string.Empty : WhitespaceRegex().Replace(HtmlEntity.DeEntitize(node.InnerText), " ").Trim();

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string url, CancellationToken cancellationToken)
    {
        var pageRedirects = 0;
        for (var attempt = 1; ; attempt++)
        {
            await Task.Delay(attempt == 1 ? RequestSpacing : TimeSpan.FromSeconds(5 * attempt), cancellationToken);

            try
            {
                var response = await client.GetAsync(url, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return response;
                }

                // Renamed news articles answer 308 without a Location header; the target is only given in the page.
                if (response.StatusCode == HttpStatusCode.PermanentRedirect && pageRedirects < MaxPageRedirects)
                {
                    var redirect = PageRedirectRegex().Match(await response.Content.ReadAsStringAsync(cancellationToken));
                    if (redirect.Success)
                    {
                        url = new Uri(response.RequestMessage!.RequestUri!, redirect.Groups["path"].Value).AbsoluteUri;
                        response.Dispose();
                        pageRedirects++;
                        attempt = 0;
                        continue;
                    }
                }

                var status = response.StatusCode;
                response.Dispose();
                throw new HttpRequestException($"HTTP {(int)status} for {url}", null, status);
            }
            catch (Exception exception) when (attempt < MaxAttempts && IsTransient(exception, cancellationToken))
            {
                Console.WriteLine($"[collect] Retrying after: {exception.Message}");
            }
        }
    }

    private static bool IsTransient(Exception exception, CancellationToken cancellationToken) => exception switch
    {
        HttpRequestException { StatusCode: { } status } => (int)status >= 500 || status is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout,
        HttpRequestException { InnerException: BlockedAddressException } => false,
        HttpRequestException { HttpRequestError: HttpRequestError.ConfigurationLimitExceeded } => false,
        HttpRequestException => true,
        TaskCanceledException => !cancellationToken.IsCancellationRequested,
        _ => false
    };

    [GeneratedRegex(@"/wow/topic/(?<region>eu|us)-en/(?<id>\d+)-", RegexOptions.IgnoreCase)]
    private static partial Regex TopicLinkRegex();

    // A single leading slash keeps the redirect on the same host.
    [GeneratedRegex(@"NEXT_REDIRECT;replace;(?<path>/[^/;""\\][^;""\\]*);")]
    private static partial Regex PageRedirectRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}

internal sealed record FeedItem(string Link, string Region, long Id, DateTimeOffset Published);

internal sealed record FetchedPost(FeedItem Item, string Title, string Category, string SourceUrl, string Html, IReadOnlyList<string> ImageUrls);
