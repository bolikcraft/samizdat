using System.Text;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Samizdat.Core.Rendering;

/// Идентификатор заголовка в html: тот же получается и у заголовка, и у ссылки на него.
public static class HeadingId
{
    /// Буквы и цифры остаются, пробел — "-"; пустой результат — "section".
    public static string Slug(string text)
    {
        var slug = new StringBuilder();
        var dash = false;
        foreach (var symbol in text)
        {
            if (char.IsWhiteSpace(symbol))
            {
                dash = slug.Length > 0;
                continue;
            }
            if (!char.IsLetterOrDigit(symbol) && symbol is not ('-' or '_')) continue;
            if (dash) slug.Append('-');
            dash = false;
            slug.Append(char.ToLowerInvariant(symbol));
        }
        // Только знаки («---») дают тот же запасной id, что и пустой текст.
        var id = slug.ToString();
        return id.Any(char.IsLetterOrDigit) ? id : "section";
    }

    /// Текст заголовка без разметки, как его видит читатель.
    public static string TextOf(HeadingBlock heading)
    {
        var text = new StringBuilder();
        foreach (var inline in heading.Inline?.Descendants() ?? [])
        {
            switch (inline)
            {
                case LiteralInline literal: text.Append(literal.Content.ToString()); break;
                case CodeInline code: text.Append(code.Content); break;
                case WikiLink link: text.Append(link.Text); break;
                case HtmlEntityInline entity: text.Append(entity.Transcoded.ToString()); break;
            }
        }
        return text.ToString();
    }
}

/// Ставит id на заголовки документа вместо тех, что выдумал Markdig ("section", "section-1").
public static class HeadingIdTransformer
{
    public static void Apply(MarkdownDocument document)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var heading in document.Descendants<HeadingBlock>())
        {
            var id = HeadingId.Slug(HeadingId.TextOf(heading));
            var candidate = id;
            for (var repeat = 1; !used.Add(candidate); repeat++) candidate = $"{id}-{repeat}";
            heading.GetAttributes().Id = candidate;
        }
    }
}
