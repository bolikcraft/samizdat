using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Samizdat.Core.Rendering;

/// Цели вики-ссылок статьи — из них собирается таблица обратных ссылок.
public static class WikiLinks
{
    // Рабочий код (ArticleIndexer) зовёт только перегрузку от MarkdownDocument — эта живёт ради
    // тестов, как независимый от него эталон разбора.
    public static IReadOnlyList<string> Targets(string markdown)
        => Targets(Markdig.Markdown.Parse(markdown, IndexPipeline.Instance));

    // Документ передавайте до CalloutTransformer.Apply — ссылки собираются так же, как при
    // разборе строки с нуля (тот тоже не трансформирует коллауты).
    public static IReadOnlyList<string> Targets(MarkdownDocument document)
        {
            var targets = document
                .Descendants<WikiLink>()
                .Where(link => !link.IsPictureEmbed)
                .Select(link => link.Target)
                .ToList();

            // Адрес "%20" раскодируется так же, как в NoteLinkTransformer.Apply.
            targets.AddRange(document.Descendants<LinkInline>()
                .Where(link => !link.IsImage)
                .Select(link => NoteLinkTransformer.Target(link.Url))
                .OfType<string>()
                .Select(Uri.UnescapeDataString));
            return targets;
        }
}
