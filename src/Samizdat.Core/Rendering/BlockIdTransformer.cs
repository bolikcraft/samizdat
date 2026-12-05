using System.Text;
using System.Text.RegularExpressions;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Markdig.Extensions.Tables;

namespace Samizdat.Core.Rendering;

/// Идентификатор блока Obsidian: "^abc123" в конце абзаца. Из текста убирается и становится id
/// абзаца, чтобы ссылка [[#^abc123]] вела на него.
public static partial class BlockIdTransformer
{
    [GeneratedRegex(@"\s+\^(?<id>[\p{L}\p{N}-]+)$")]
    private static partial Regex TrailingId();

    public static void Apply(MarkdownDocument document)
    {
        foreach (var paragraph in document.Descendants<ParagraphBlock>().ToList())
        {
            // В таблице id ставится на строку, а не на ячейку: там остаётся текстом.
            if (paragraph.Parent is TableCell) continue;

            // Разбор делит "^abc123" на отдельные литералы, хвост собирается из соседних.
            var literals = new List<LiteralInline>();
            var text = new StringBuilder();
            for (Inline? inline = paragraph.Inline?.LastChild; inline is LiteralInline literal; inline = literal.PreviousSibling)
            {
                literals.Add(literal);
                text.Insert(0, literal.Content.ToString());
            }

            var match = TrailingId().Match(text.ToString());
            if (!match.Success) continue;

            var cut = match.Length;
            foreach (var literal in literals)
            {
                var length = literal.Content.End - literal.Content.Start + 1;
                literal.Content.End -= Math.Min(cut, length);
                if (cut < length) break;
                cut -= length;
                literal.Remove();
            }

            var id = "^" + match.Groups["id"].Value;
            // У элемента списка с одним абзацем id стоит на самом элементе, как в Obsidian.
            var item = paragraph.Parent as ListItemBlock;
            if (item is not null && item.Count == 1) item.GetAttributes().Id = id;
            else paragraph.GetAttributes().Id = id;
        }
    }

    /// Снимает id со всех блоков: внутри вставки они повторили бы id статьи-источника.
    public static void ClearIds(MarkdownDocument document)
    {
        foreach (var block in document.Descendants<Block>()) block.TryGetAttributes()?.Id = null;
    }

    /// Блок с идентификатором "^id" или null.
    public static Block? Find(MarkdownDocument document, string id)
    {
        var full = "^" + id;
        return document.Descendants<Block>()
            .FirstOrDefault(block => block.TryGetAttributes()?.Id == full);
    }
}
