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
    private static readonly TimeSpan RequestSpacing = TimeSpan.FromMilliseconds(500);

    private static readonly HashSet<string> RemovedElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "iframe", "svg", "noscript", "template", "video", "audio"
    };

    private readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(60) };
    private readonly Dictionary<string, IReadOnlyDictionary<long, string>> categoriesByRegion = new(StringComparer.Ordinal);

    public PostFetcher() => client.DefaultRequestHeaders.UserAgent.ParseAdd("PostCollector/1.0");

    public void Dispose() => client.Dispose();

    public async Task<IReadOnlyList<FeedItem>> ReadFeedAsync(string feedUrl, CancellationToken cancellationToken)
    {
        using var response = await GetAsync(feedUrl, cancellationToken);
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

    /// <summary>Returns null when the image is permanently unavailable.</summary>
    public async Task<byte[]?> DownloadImageAsync(string url, CancellationToken cancellationToken)
    {
        if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            var separator = url.IndexOf(";base64,", StringComparison.OrdinalIgnoreCase);
            return separator < 0 ? null : Convert.FromBase64String(url[(separator + 8)..]);
        }

        try
        {
            using var response = await GetAsync(url, cancellationToken);
            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        catch (HttpRequestException exception) when (IsGone(exception))
        {
            return null;
        }
    }

    public static bool IsGone(HttpRequestException exception) =>
        exception.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone;

    private async Task<FetchedPost> FetchNewsAsync(FeedItem item, CancellationToken cancellationToken)
    {
        var locale = item.Region == "eu" ? "en-gb" : "en-us";
        using var response = await GetAsync($"https://news.blizzard.com/{locale}/article/{item.Id}", cancellationToken);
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
        using var response = await GetAsync($"{forumRoot}/t/{item.Id}.json", cancellationToken);
        using var topic = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

        var root = topic.RootElement;
        var title = root.GetProperty("title").GetString() ?? string.Empty;
        var html = root.GetProperty("post_stream").GetProperty("posts")[0].GetProperty("cooked").GetString() ?? string.Empty;
        var categories = await GetCategoriesAsync(item.Region, forumRoot, cancellationToken);
        var category = categories.GetValueOrDefault(root.GetProperty("category_id").GetInt64(), "Forums");

        return CreatePost(item, title, $"{category} ({item.Region.ToUpperInvariant()})", new Uri($"{forumRoot}/t/{item.Id}/1"), html);
    }

    private async Task<IReadOnlyDictionary<long, string>> GetCategoriesAsync(string region, string forumRoot, CancellationToken cancellationToken)
    {
        if (categoriesByRegion.TryGetValue(region, out var cached))
        {
            return cached;
        }

        using var response = await GetAsync($"{forumRoot}/site.json", cancellationToken);
        using var site = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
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
            // Lightbox captions and emoji would otherwise show up as text noise or stand-alone images.
            if (node.NodeType == HtmlNodeType.Comment
                || RemovedElements.Contains(node.Name)
                || (node.Name == "div" && node.HasClass("meta"))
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

            if (source.Length == 0)
            {
                node.Remove();
                continue;
            }

            imageUrls.Add(source.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ? source : new Uri(sourceUrl, source).AbsoluteUri);
            node.SetAttributeValue("src", GetImageFileName(imageUrls.Count));
        }

        return new FetchedPost(item, title.Trim(), category, sourceUrl.AbsoluteUri, document.DocumentNode.InnerHtml.Trim(), imageUrls);
    }

    public static string GetImageFileName(int index) => $"image-{index}.jpg";

    private static string GetText(HtmlNode? node) =>
        node is null ? string.Empty : WhitespaceRegex().Replace(HtmlEntity.DeEntitize(node.InnerText), " ").Trim();

    private async Task<HttpResponseMessage> GetAsync(string url, CancellationToken cancellationToken)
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
