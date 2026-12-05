using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Samizdat.Core.Rendering;

/// Тег вместе с решёткой.
public sealed class TagInline : LeafInline
{
    public string Text { get; init; } = "";
}

public sealed class TagInlineParser : InlineParser
{
    public TagInlineParser() => OpeningCharacters = ['#'];

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        var start = slice.Start;
        // C# — не тег: перед решёткой нет буквы, цифры, другой решётки и слеша.
        if (start > 0)
        {
            var before = slice.Text[start - 1];
            if (char.IsLetterOrDigit(before) || before is '#' or '/') return false;
        }

        start = slice.Start + 1;
        slice.NextChar();
        while (IsTagChar(slice.CurrentChar)) slice.NextChar();
        var end = slice.Start;
        while (end > start && slice.Text[end - 1] == '/') end--;
        var text = slice.Text[start..end];
        // Только из цифр тега не бывает.
        if (!text.Any(symbol => char.IsLetter(symbol) || symbol is '_' or '-'))
        {
            slice.Start = start - 1;
            return false;
        }

        slice.Start = end;
        processor.Inline = new TagInline { Text = "#" + text };
        return true;
    }

    static bool IsTagChar(char symbol) => char.IsLetterOrDigit(symbol) || symbol is '_' or '-' or '/';
}

public static class TagCleanup
{
    /// Тег в тексте ссылки остаётся текстом: ссылка в ссылку не вкладывается.
    public static void RemoveTagsInsideLinks(MarkdownDocument document)
    {
        foreach (var tag in document.Descendants<TagInline>().ToArray())
        {
            for (var parent = tag.Parent; parent is not null; parent = parent.Parent)
            {
                if (parent is not LinkInline) continue;
                tag.ReplaceBy(new LiteralInline(tag.Text));
                break;
            }
        }
    }
}

/// Плашка тега; кто может искать, получает ссылку на поиск по тексту тега.
public sealed class TagRenderer(bool linked) : HtmlObjectRenderer<TagInline>
{
    protected override void Write(HtmlRenderer renderer, TagInline tag)
    {
        if (linked)
        {
            renderer.Write("<a class=\"tag\" href=\"/search?q=");
            renderer.WriteEscape(Uri.EscapeDataString(tag.Text[1..]));
            renderer.Write("\">");
        }
        else renderer.Write("<span class=\"tag\">");
        renderer.WriteEscape(tag.Text);
        renderer.Write(linked ? "</a>" : "</span>");
    }
}

public sealed class TagExtension : IMarkdownExtension
{
    public void Setup(MarkdownPipelineBuilder pipeline)
    {
        // Последним: код, экранирование и [[ссылки]] забирают свою решётку раньше.
        pipeline.InlineParsers.Add(new TagInlineParser());
    }

    public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer) { }
}
