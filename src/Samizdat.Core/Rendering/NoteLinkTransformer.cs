using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Samizdat.Core.Rendering;

/// Превращает Markdown-ссылку на заметку ("[текст](Заметка.md#Раздел)") в ссылку на статью.
/// Заметки нет на сервере — ссылка остаётся текстом, как и вики-ссылка.
public static class NoteLinkTransformer
{
    /// Путь заметки без ".md" или null, если адрес ведёт не на заметку.
    public static string? Target(string? url)
    {
        if (url is not { Length: > 0 } || url.StartsWith('/') || ImagePathTransformer.HasScheme(url))
            return null;

        var anchor = url.IndexOf('#');
        var path = anchor < 0 ? url : url[..anchor];
        return path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? path[..^3] : null;
    }

    /// slug — статья, которую рендерим. embed: true — ссылка на эту же статью оставляет адрес.
    public static void Apply(MarkdownDocument document, string slug, IArticleLookup articles,
                              bool embed = false)
    {
        foreach (var link in document.Descendants<LinkInline>().ToList())
        {
            if (link.IsImage || link.Url is not { Length: > 0 } url) continue;

            if (url[0] == '#')
            {
                // Во вставке такая ссылка должна вести на статью-источник, а не на страницу-хозяина.
                if (Anchor(url) is { } own) link.Url = (embed ? "/" + slug : "") + own;
                continue;
            }

            var target = Decode(Target(url));
            if (target is null) continue;

            var article = articles.Resolve(target);
            if (article is null)
            {
                Unwrap(link);
                continue;
            }

            var hasAnchor = url.IndexOf('#') >= 0;
            var anchor = hasAnchor ? Anchor(url) : "";
            if (anchor is null) continue;
            link.Url = (hasAnchor && article == slug && !embed ? "" : "/" + article) + anchor;
        }
    }

    /// "#раздел" с пересчитанным заголовком; якорь на блок ("#^abc123") остаётся как был.
    /// Есть ли такой заголовок в статье, не проверяется: ссылка остаётся ссылкой.
    static string? Anchor(string url)
    {
        var anchor = Decode(url[url.IndexOf('#')..]);
        if (anchor is null) return null;
        return anchor.StartsWith("#^", StringComparison.Ordinal)
            ? anchor
            : "#" + HeadingId.Slug(anchor[1..]);
    }

    /// "%20" в адресе — пробел. Кривая кодировка — null, ссылку не трогаем.
    static string? Decode(string? text)
    {
        try { return text is null ? null : Uri.UnescapeDataString(text); }
        catch (UriFormatException) { return null; }
    }

    /// Убирает ссылку, её текст остаётся в родителе на том же месте.
    static void Unwrap(LinkInline link)
    {
        while (link.FirstChild is { } child)
        {
            child.Remove();
            link.InsertBefore(child);
        }
        link.Remove();
    }
}
