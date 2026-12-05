using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Samizdat.Core.Rendering;

/// Блочный комментарий <c>%%…%%</c>: от отбивки до строки с закрывающими знаками.
public sealed class CommentBlock : LeafBlock
{
    public CommentBlock(BlockParser parser) : base(parser) => ProcessInlines = false;
}

public sealed class CommentBlockParser : BlockParser
{
    public override BlockState TryOpen(BlockProcessor processor)
    {
        if (processor.IsCodeIndent) return BlockState.None;

        var line = processor.Line.ToString();
        // Вторые %% на этой строке — строчный комментарий внутри абзаца, его разбирает абзац.
        if (!line.StartsWith("%%", StringComparison.Ordinal)
            || line.IndexOf("%%", 2, StringComparison.Ordinal) >= 0)
            return BlockState.None;

        processor.NewBlocks.Push(new CommentBlock(this));
        return BlockState.Continue;
    }

    public override BlockState TryContinue(BlockProcessor processor, Block block)
    {
        var line = processor.Line.Text.AsSpan(processor.Line.Start, processor.Line.Length);
        if (line.Contains("%%", StringComparison.Ordinal)) return BlockState.BreakDiscard;
        return BlockState.Continue;
    }
}

/// Строчный комментарий <c>%%…%%</c> внутри абзаца.
public sealed class CommentInline : LeafInline;

public sealed class CommentInlineParser : InlineParser
{
    public CommentInlineParser() => OpeningCharacters = ['%'];

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        if (slice.PeekChar() != '%') return false;

        var start = slice.Start;
        // Открывающая пара — знаки 0 и 1, поиск закрытия идёт со второго.
        slice.NextChar();
        slice.NextChar();
        while (slice.CurrentChar != '\0')
        {
            if (slice.CurrentChar == '%' && slice.PeekChar() == '%')
            {
                slice.NextChar();
                slice.NextChar();
                processor.Inline = new CommentInline();
                return true;
            }
            slice.NextChar();
        }

        slice.Start = start;
        return false;
    }
}

/// Ничего не пишет: комментарий не должен дойти до страницы.
public sealed class CommentBlockRenderer : HtmlObjectRenderer<CommentBlock>
{
    protected override void Write(HtmlRenderer renderer, CommentBlock block) { }
}

public sealed class CommentInlineRenderer : HtmlObjectRenderer<CommentInline>
{
    protected override void Write(HtmlRenderer renderer, CommentInline inline) { }
}

public sealed class CommentExtension : IMarkdownExtension
{
    public void Setup(MarkdownPipelineBuilder pipeline)
    {
        pipeline.BlockParsers.InsertBefore<ParagraphBlockParser>(new CommentBlockParser());
        pipeline.InlineParsers.Add(new CommentInlineParser());
    }

    public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer) { }
}
