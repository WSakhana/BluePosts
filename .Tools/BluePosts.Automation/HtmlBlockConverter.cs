using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace BluePosts.Automation;

/// <summary>
/// Turns the HTML of a post into the flat list of blocks the addon renders. Every piece of text must end up in a block:
/// unknown elements are walked through instead of being dropped.
/// </summary>
internal sealed partial class HtmlBlockConverter(Func<string, GeneratedImageEntry?> resolveImage)
{
    private const string TableCellSeparator = " – ";

    private static readonly HashSet<string> InlineElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "abbr", "b", "bdi", "big", "br", "button", "cite", "code", "del", "dfn", "em", "font", "i", "ins", "kbd", "label",
        "mark", "q", "s", "samp", "small", "span", "strike", "strong", "sub", "sup", "time", "tt", "u", "var", "wbr"
    };

    private readonly List<PostBlock> blocks = [];

    public List<PostBlock> Convert(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml($"<root>{html.Replace("&nbsp;", "&#160;", StringComparison.Ordinal)}</root>");

        if (document.DocumentNode.SelectSingleNode("/root") is { } root)
        {
            ProcessChildren(root);
        }

        return blocks;
    }

    public static string GetCleanText(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : WhitespaceRegex().Replace(HtmlEntity.DeEntitize(value), " ").Trim();

    /// <summary>Consecutive text and inline elements form one paragraph; anything else is handled on its own.</summary>
    private void ProcessChildren(HtmlNode node)
    {
        var inlineText = new StringBuilder();
        foreach (var child in node.ChildNodes)
        {
            if (IsInline(child))
            {
                AppendText(inlineText, child);
                continue;
            }

            FlushParagraph(inlineText);
            ProcessElement(child);
        }

        FlushParagraph(inlineText);
    }

    private void ProcessElement(HtmlNode node)
    {
        switch (node.Name.ToLowerInvariant())
        {
            case "h1":
                AddHeading("h1", node, upperCase: true);
                break;

            case "h2":
            case "h4":
                AddHeading("h2", node, upperCase: true);
                break;

            case "h3":
            case "h5":
            case "h6":
                AddHeading("h3", node, upperCase: false);
                break;

            case "hr":
                blocks.Add(new PostBlock("hr"));
                break;

            case "img":
                AddImage(node);
                break;

            case "p" when !node.Descendants("img").Any():
                AddParagraph(GetText(node), isHeading: IsHeadingParagraph(node));
                break;

            case "ul":
            case "ol":
                ProcessList(node, level: 0);
                break;

            case "table":
                ProcessTable(node);
                break;

            case "pre":
                foreach (var line in HtmlEntity.DeEntitize(node.InnerText).Split('\n'))
                {
                    AddParagraph(GetCleanText(line));
                }

                break;

            default:
                ProcessChildren(node);
                break;
        }
    }

    private void ProcessList(HtmlNode list, int level)
    {
        var isOrdered = IsElement(list, "ol");
        var number = 0;
        foreach (var child in list.ChildNodes)
        {
            if (IsElement(child, "li"))
            {
                number++;
                ProcessListItem(child, level, isOrdered ? number : null);
            }
            else if (IsList(child))
            {
                ProcessList(child, level + 1);
            }
            else if (child.NodeType == HtmlNodeType.Element)
            {
                ProcessElement(child);
            }
            else
            {
                AddParagraph(GetText(child));
            }
        }
    }

    private void ProcessListItem(HtmlNode item, int level, int? number)
    {
        var text = new StringBuilder();
        var nested = new List<HtmlNode>();
        CollectListItem(item, text, nested);

        var clean = GetCleanText(text.ToString());
        if (IsDeveloperNote(clean))
        {
            AddDeveloperNote(clean, level);
        }
        else if (clean.Length > 0)
        {
            blocks.Add(new PostBlock("list_item", clean, Level: level, Number: number));
        }

        foreach (var node in nested)
        {
            if (IsElement(node, "img"))
            {
                AddImage(node);
            }
            else
            {
                ProcessList(node, level + 1);
            }
        }
    }

    // Images and nested lists can sit at any depth inside an item, for example in a link or a division.
    private static void CollectListItem(HtmlNode node, StringBuilder text, List<HtmlNode> nested)
    {
        foreach (var child in node.ChildNodes)
        {
            if (IsList(child) || IsElement(child, "img"))
            {
                nested.Add(child);
                text.Append(' ');
            }
            else if (IsInline(child))
            {
                AppendText(text, child);
            }
            else
            {
                text.Append(' ');
                CollectListItem(child, text, nested);
                text.Append(' ');
            }
        }
    }

    // One line per row reads better than one line per cell. Cells that hold more than text keep their own blocks.
    private void ProcessTable(HtmlNode table)
    {
        foreach (var child in table.ChildNodes)
        {
            if (IsElement(child, "thead") || IsElement(child, "tbody") || IsElement(child, "tfoot"))
            {
                ProcessTable(child);
            }
            else if (IsElement(child, "tr") && !child.Descendants().Any(IsComplexCellContent))
            {
                var cells = child.ChildNodes
                    .Where(cell => cell.NodeType == HtmlNodeType.Element)
                    .Select(GetText)
                    .Where(cell => cell.Length > 0);
                AddParagraph(string.Join(TableCellSeparator, cells), isHeading: child.ChildNodes.All(cell => !IsElement(cell, "td")));
            }
            else
            {
                ProcessChildren(child);
            }
        }
    }

    private static bool IsComplexCellContent(HtmlNode node) => IsList(node) || IsElement(node, "img") || IsElement(node, "table");

    private void FlushParagraph(StringBuilder text)
    {
        AddParagraph(GetCleanText(text.ToString()));
        text.Clear();
    }

    private void AddParagraph(string text, bool isHeading = false)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (IsDeveloperNote(text))
        {
            AddDeveloperNote(text, level: null);
            return;
        }

        blocks.Add(new PostBlock(isHeading ? "h3" : "p", text));
    }

    private void AddDeveloperNote(string text, int? level) =>
        blocks.Add(new PostBlock("dev_note", DeveloperNoteRegex().Replace(text, string.Empty), Level: level));

    private void AddHeading(string type, HtmlNode node, bool upperCase)
    {
        var text = GetText(node);
        if (text.Length > 0)
        {
            blocks.Add(new PostBlock(type, upperCase ? text.ToUpperInvariant() : text));
        }

        foreach (var image in node.Descendants("img"))
        {
            AddImage(image);
        }
    }

    private void AddImage(HtmlNode node)
    {
        var source = node.GetAttributeValue("src", string.Empty);
        if (!string.IsNullOrWhiteSpace(source) && resolveImage(source) is { } image)
        {
            blocks.Add(new PostBlock("image", Width: image.Width, Height: image.Height, U: image.U, V: image.V, File: image.File));
        }
    }

    // A short paragraph made only of bold text is a heading in Blizzard's posts.
    private static bool IsHeadingParagraph(HtmlNode node)
    {
        var text = GetText(node);
        return text.Length is > 0 and <= 90
            && node.ChildNodes.All(child => child.NodeType == HtmlNodeType.Text || IsElement(child, "strong"))
            && node.ChildNodes.Any(child => IsElement(child, "strong"));
    }

    private static string GetText(HtmlNode node)
    {
        var text = new StringBuilder();
        AppendText(text, node);
        return GetCleanText(text.ToString());
    }

    private static void AppendText(StringBuilder text, HtmlNode node)
    {
        if (node.NodeType == HtmlNodeType.Text)
        {
            text.Append(node.InnerText);
            return;
        }

        if (node.NodeType != HtmlNodeType.Element)
        {
            return;
        }

        // Line breaks and nested blocks separate words even when the markup has no space there.
        var separates = IsElement(node, "br") || !InlineElements.Contains(node.Name);
        text.Append(separates ? " " : string.Empty);
        foreach (var child in node.ChildNodes)
        {
            AppendText(text, child);
        }

        text.Append(separates ? " " : string.Empty);
    }

    private static bool IsInline(HtmlNode node) => node.NodeType switch
    {
        HtmlNodeType.Element => InlineElements.Contains(node.Name)
            && node.Descendants().All(child => child.NodeType != HtmlNodeType.Element || InlineElements.Contains(child.Name)),
        _ => true
    };

    private static bool IsList(HtmlNode node) => IsElement(node, "ul") || IsElement(node, "ol");

    private static bool IsElement(HtmlNode node, string name) =>
        node.NodeType == HtmlNodeType.Element && node.Name.Equals(name, StringComparison.OrdinalIgnoreCase);

    private static bool IsDeveloperNote(string text) => DeveloperNoteRegex().IsMatch(text);

    [GeneratedRegex(@"^(?i:Developers.? notes:)\s*")]
    private static partial Regex DeveloperNoteRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}

internal sealed record PostBlock(
    string Type,
    string? Text = null,
    int? Level = null,
    int? Number = null,
    int? Width = null,
    int? Height = null,
    double? U = null,
    double? V = null,
    string? File = null);
