using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Samizdat.Core.Rendering;

/// Переписывает относительные адреса картинок обычной разметки на базу вложений.
/// Без этого браузер считает адрес от страницы статьи и файл не находится.
public static class ImagePathTransformer
{
    public static void Apply(MarkdownDocument document, string attachmentBase)
    {
        foreach (var image in document.Descendants<LinkInline>().ToList())
        {
            if (!image.IsImage) continue;

            if (image.Url is { Length: > 0 } url && !url.StartsWith('/') && !HasScheme(url))
            {
                // Вложения лежат в папке статьи плоско, поэтому от адреса берётся только имя файла.
                image.Url = attachmentBase + Path.GetFileName(url);
            }

            // Подпись — текст детей ссылки: Label у обычной ссылки "[текст](адрес)" пуст.
            var caption = string.Concat(image.Descendants<LiteralInline>().Select(item => item.Content.ToString()));
            var (alt, width, height) = EmbedSize.Parse(caption);
            if (width is null && height is null) continue;

            // Alt рендер пишет из детей ссылки, поэтому заменяются дети, а не подпись.
            var text = alt ?? Path.GetFileNameWithoutExtension(image.Url);
            while (image.FirstChild is { } child) child.Remove();
            image.AppendChild(new LiteralInline(text ?? ""));
            if (width is not null) image.GetAttributes().AddProperty("width", width);
            if (height is not null) image.GetAttributes().AddProperty("height", height);
        }
    }

    /// Схема по RFC 3986: буква, дальше буквы, цифры и "+-.", и всё это до двоеточия.
    internal static bool HasScheme(string url)
    {
        var colon = url.IndexOf(':');
        if (colon <= 0 || !char.IsAsciiLetter(url[0])) return false;

        for (var i = 1; i < colon; i++)
            if (!char.IsAsciiLetterOrDigit(url[i]) && url[i] is not ('+' or '-' or '.'))
                return false;

        return true;
    }
}
