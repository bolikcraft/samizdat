using Markdig;
using System.IO;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Samizdat.Core.Rendering;

/// <summary>
/// Вставка заметки, которая стоит в абзаце одна: рисуется блоком, а не строкой.
/// </summary>
public sealed class EmbedBlock(BlockParser parser) : LeafBlock(parser)
{
    public required WikiLink Link { get; init; }
}

public sealed class EmbedBlockRenderer(EmbedContext context) : HtmlObjectRenderer<EmbedBlock>
{
    protected override void Write(HtmlRenderer renderer, EmbedBlock block)
    {
        switch (NoteEmbed.Write(renderer, context, block.Link))
        {
            case EmbedResult.Missing:
                renderer.Write("<p>").WriteEscape(block.Link.Text).Write("</p>");
                break;
            case EmbedResult.Cycle:
                renderer.Write("<p>");
                renderer.Render(new WikiLink { Target = block.Link.Target, Label = block.Link.Label });
                renderer.Write("</p>");
                break;
        }
    }
}

/// <summary>
/// Общее для одного рендера страницы: конвейер, поиск статей, читатель и стек статей.
/// </summary>
public sealed class EmbedContext(MarkdownPipeline pipeline, IArticleLookup articles, IArticleReader reader)
{
    public MarkdownPipeline Pipeline { get; } = pipeline;
    public IArticleLookup Articles { get; } = articles;
    public IArticleReader Reader { get; } = reader;

    /// <summary>
    /// Статьи, чьи блоки рисуются сейчас. Стек пуст в начале рендера страницы.
    /// </summary>
    public List<string> Stack { get; } = [];

    /// <summary>
    /// Статья, относительно которой считаются ссылки без имени и вложения.
    /// </summary>
    public string CurrentSlug { get; set; } = "";

    public string AttachmentBase { get; set; } = "";
}

public enum EmbedResult { Written, Missing, Cycle }

public static class EmbedBlocks
{
    /// <summary>
    /// Абзац, в котором кроме вставки заметки ничего нет, становится EmbedBlock.
    /// </summary>
    public static void Promote(MarkdownDocument document)
    {
        foreach (var paragraph in document.Descendants<ParagraphBlock>().ToList())
        {
            if (OnlyEmbed(paragraph) is { } link)
                paragraph.ReplaceBy(new EmbedBlock(paragraph.Parser!) { Link = link });
        }
    }

    static WikiLink? OnlyEmbed(ParagraphBlock paragraph)
    {
        WikiLink? embed = null;
        for (Inline? inline = paragraph.Inline?.FirstChild; inline is not null; inline = inline.NextSibling)
        {
            if (inline is LiteralInline { Content: var content } && content.IsEmptyOrWhitespace()) continue;
            if (embed is not null || inline is not WikiLink { IsEmbed: true, IsPictureEmbed: false } link)
                return null;
            embed = link;
        }
        return embed;
    }
}

public static class NoteEmbed
{
    /// <summary>
    /// Глубина, с которой вставка перестаёт раскрываться и остаётся ссылкой.
    /// </summary>
    const int MaxDepth = 10;

    public static EmbedResult Write(HtmlRenderer renderer, EmbedContext context, WikiLink link)
    {
        var (name, anchor) = WikiLinkTarget.Split(link.Target);
        // Цель без имени ("![[#Раздел]]") — раздел статьи, на которой стоит вставка.
        var slug = name.Length == 0 ? context.CurrentSlug : context.Articles.Resolve(name);
        if (slug is null || context.Reader.Body(slug) is not { } body) return EmbedResult.Missing;

        // Статья в стеке уже рисуется: дальше раскрывать — зациклиться.
        if (context.Stack.Contains(slug) || context.Stack.Count >= MaxDepth) return EmbedResult.Cycle;

        var document = Markdig.Markdown.Parse(body, context.Pipeline);
        TagCleanup.RemoveTagsInsideLinks(document);
        CalloutTransformer.Apply(document);
        BlockIdTransformer.Apply(document);
        EmbedBlocks.Promote(document);
        var blocks = Select(document, anchor);
        // После выбора блоков: раньше поиск блока по id ничего не найдёт.
        BlockIdTransformer.ClearIds(document);
        if (blocks is null) return EmbedResult.Missing;

        var slugBefore = context.CurrentSlug;
        var attachmentsBefore = context.AttachmentBase;
        context.CurrentSlug = slug;
        context.AttachmentBase = $"/{slug}/";
        context.Stack.Add(slug);
        // Плотный элемент списка рисует абзацы без <p>; внутри вставки абзацы остаются абзацами.
        var implicitParagraph = renderer.ImplicitParagraph;
        // Блоки пишутся через отдельный писатель: переводы строк вокруг них не нужны внутри div.
        var outer = renderer.Writer;
        var inner = new StringWriter();
        try
        {
            ImagePathTransformer.Apply(document, context.AttachmentBase);
            NoteLinkTransformer.Apply(document, slug, context.Articles, embed: true);

            renderer.Writer = inner;
            renderer.ImplicitParagraph = false;
            foreach (var block in blocks) renderer.Render(block);
            renderer.Writer = outer;
            renderer.Write("<div class=\"embed\">").Write(inner.ToString().Trim('\n')).Write("</div>");
        }
        finally
        {
            renderer.ImplicitParagraph = implicitParagraph;
            context.Stack.RemoveAt(context.Stack.Count - 1);
            context.CurrentSlug = slugBefore;
            context.AttachmentBase = attachmentsBefore;
        }
        return EmbedResult.Written;
    }

    /// <summary>
    /// Блоки вставки: вся заметка, раздел от заголовка или блок с id. null — цель не найдена.
    /// </summary>
    static List<Block>? Select(MarkdownDocument document, string anchor)
    {
        if (anchor.Length == 0) return [.. document];

        if (anchor.StartsWith("#^", StringComparison.Ordinal))
        {
            var block = BlockIdTransformer.Find(document, anchor[2..]);
            return block is null ? null : [block];
        }

        var wanted = anchor[1..];
        var heading = document.Descendants<HeadingBlock>().FirstOrDefault(item =>
        {
            var text = HeadingId.TextOf(item);
            return text == wanted || HeadingId.Slug(text) == wanted;
        });
        if (heading?.Parent is not ContainerBlock parent) return null;

        var blocks = new List<Block>();
        for (var i = parent.IndexOf(heading); i < parent.Count; i++)
        {
            // Раздел кончается на заголовке того же или более высокого уровня.
            if (blocks.Count > 0 && parent[i] is HeadingBlock next && next.Level <= heading.Level) break;
            blocks.Add(parent[i]);
        }
        return blocks;
    }
}
