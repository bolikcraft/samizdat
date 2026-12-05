using Markdig;
using Markdig.Renderers;
using Markdig.Syntax;

namespace Samizdat.Core.Rendering;

public sealed class ArticleRenderer
{
    readonly MarkdownPipeline pipeline = SharedPipeline.Builder().Build();

    /// slug нужен, чтобы собрать путь к вложениям статьи; attachmentBase его подменяет
    /// (гостевая страница отдаёт вложения через свой маршрут).
    /// diagrams: блок mermaid идёт схемой для app/assets/diagrams.js, иначе обычным кодом.
    /// title — заголовок, который тема печатает в h1. Такой же заголовок первым блоком заметки не выводится.
    /// reader — читает тела статей для вставок; без него вставка заметки остаётся ссылкой.
    public string Render(string markdown, string slug, IArticleLookup articles, string? attachmentBase = null,
                         bool diagrams = false, string? title = null, IArticleReader? reader = null)
    {
        var attachments = attachmentBase ?? $"/{slug}/";

        var document = Markdig.Markdown.Parse(markdown, pipeline);
        if (title is not null && document.FirstOrDefault() is HeadingBlock { Level: 1 } heading
            && string.Equals(HeadingId.TextOf(heading).Trim(), title.Trim(), StringComparison.Ordinal))
            document.Remove(heading);
        TagCleanup.RemoveTagsInsideLinks(document);
        EmbedContext? embeds = reader is null ? null : new EmbedContext(pipeline, articles, reader)
        {
            CurrentSlug = slug,
            AttachmentBase = attachments,
        };
        if (embeds is not null) EmbedBlocks.Promote(document);
        CalloutTransformer.Apply(document);
        BlockIdTransformer.Apply(document);
        HeadingIdTransformer.Apply(document);
        ImagePathTransformer.Apply(document, attachments);
        NoteLinkTransformer.Apply(document, slug, articles);

        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        pipeline.Setup(renderer);
        // Штатный рендерер кода меняется на свой: MermaidRenderer отдаёт ему все прочие блоки.
        var code = new ArticleCodeRenderer();
        var renderers = renderer.ObjectRenderers;
        renderers[renderers.IndexOf(renderers.First(item => item.Accept(renderer, typeof(FencedCodeBlock))))] = code;
        renderer.ObjectRenderers.Insert(0, new MermaidRenderer(diagrams, code));
        renderer.ObjectRenderers.Insert(0, new WikiLinkRenderer(slug, articles, attachments, embeds));
        renderer.ObjectRenderers.Insert(0, new CalloutRenderer());
        renderer.ObjectRenderers.Insert(0, new CommentBlockRenderer());
        renderer.ObjectRenderers.Insert(0, new CommentInlineRenderer());
        renderer.ObjectRenderers.Insert(0, new TaskMarkerRenderer());
        renderer.ObjectRenderers.Insert(0, new TagRenderer(linked: articles is not NoArticles));
        if (embeds is not null) renderer.ObjectRenderers.Insert(0, new EmbedBlockRenderer(embeds));
        renderer.Render(document);
        writer.Flush();
        // Чистится весь html: Markdig режет строчный HTML на отдельные теги, по одному их не проверить.
        return HtmlCleaner.Clean(writer.ToString());
    }
}
