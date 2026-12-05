using Markdig;
using Markdig.Extensions.TaskLists;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Parsers.Inlines;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Samizdat.Core.Rendering;

/// Отметка задачи в начале элемента списка: любой одиночный символ в скобках.
public sealed class TaskMarker : LeafInline
{
    public char Symbol { get; init; }
}

public sealed class TaskMarkerInlineParser : InlineParser
{
    public TaskMarkerInlineParser() => OpeningCharacters = ['['];

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        var symbol = slice.PeekChar();
        if (symbol is '\0' || slice.PeekChar(2) != ']') return false;
        // Первый символ первого абзаца элемента списка: дальше по строке скобки остаются текстом.
        if (processor.Block is not ParagraphBlock { Inline.FirstChild: null, Parent: ListItemBlock item })
            return false;

        item.GetAttributes().AddClass("task-list-item");
        (item.Parent as ListBlock)?.GetAttributes().AddClass("contains-task-list");
        slice.NextChar();
        slice.NextChar();
        slice.NextChar();
        processor.Inline = new TaskMarker { Symbol = symbol };
        return true;
    }
}

/// Флажок задачи: символ отметки уходит в data-task.
/// Отмечен флажок у любого символа, кроме пробела.
public sealed class TaskMarkerRenderer : HtmlObjectRenderer<TaskMarker>
{
    protected override void Write(HtmlRenderer renderer, TaskMarker marker)
    {
        renderer.Write("<input type=\"checkbox\" disabled=\"disabled\" data-task=\"");
        renderer.WriteEscape(marker.Symbol.ToString());
        renderer.Write("\"");
        if (!marker.Symbol.IsSpace()) renderer.Write(" checked=\"checked\"");
        renderer.Write(">");
    }
}

public sealed class TaskMarkerExtension : IMarkdownExtension
{
    public void Setup(MarkdownPipelineBuilder pipeline)
    {
        // Штатный TaskListInlineParser не проверяет позицию: делает флажок
        // из [x] и в середине строки, и не пишет data-task.
        // Все символы разбирает TaskMarkerInlineParser.
        pipeline.InlineParsers.TryRemove<TaskListInlineParser>();
        // Перед LinkInlineParser: тот съедает любую [ как разделитель ссылки, и до конца списка
        // парсер не дойдёт.
        pipeline.InlineParsers.InsertBefore<LinkInlineParser>(new TaskMarkerInlineParser());
    }

    public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer) { }
}
