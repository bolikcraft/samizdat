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

/// Отметка задачи в начале элемента списка: любой одиночный символ в скобках, кроме пробела, x и X
/// (их разбирает штатный TaskListInlineParser).
public sealed class TaskMarker : LeafInline
{
    public char Symbol { get; init; }
}

/// Штатный TaskListInlineParser с data-task на флажке: Obsidian пишет туда символ отметки, штатный
/// рендерер пишет только атрибуты объекта, поэтому атрибут кладём на TaskList.
public sealed class TaskListSymbolInlineParser : TaskListInlineParser
{
    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        var symbol = slice.PeekChar();
        if (!base.Match(processor, ref slice)) return false;
        processor.Inline!.GetAttributes().AddProperty("data-task", symbol.ToString());
        return true;
    }
}

public sealed class TaskMarkerInlineParser : InlineParser
{
    public TaskMarkerInlineParser() => OpeningCharacters = ['['];

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        var symbol = slice.PeekChar();
        if (symbol is '\0' or ' ' or 'x' or 'X' || slice.PeekChar(2) != ']') return false;
        // Первый символ первого абзаца элемента списка: дальше по строке скобки остаются текстом.
        if (processor.Block is not ParagraphBlock { Inline.FirstChild: null, Parent: ListItemBlock item })
            return false;

        item.GetAttributes().AddClass("task-list-item");
        slice.NextChar();
        slice.NextChar();
        slice.NextChar();
        processor.Inline = new TaskMarker { Symbol = symbol };
        return true;
    }
}

/// Флажок задачи: всегда отмечен, символ отметки уходит в data-task.
public sealed class TaskMarkerRenderer : HtmlObjectRenderer<TaskMarker>
{
    protected override void Write(HtmlRenderer renderer, TaskMarker marker)
    {
        renderer.Write("<input type=\"checkbox\" disabled=\"disabled\" data-task=\"");
        renderer.WriteEscape(marker.Symbol.ToString());
        renderer.Write("\" checked=\"checked\">");
    }
}

public sealed class TaskMarkerExtension : IMarkdownExtension
{
    public void Setup(MarkdownPipelineBuilder pipeline)
    {
        // Штатный парсер остаётся решать, задача это или текст ([ ], [x], [X]), но добавляет data-task.
        // Замена действует только там, где штатный парсер уже есть (UseAdvancedExtensions).
        pipeline.InlineParsers.Replace<TaskListInlineParser>(new TaskListSymbolInlineParser());
        // Сразу за штатным TaskListInlineParser: остальное — здесь.
        // Перед LinkInlineParser: тот съедает любую [ как разделитель ссылки, и до конца списка
        // парсер не дойдёт.
        pipeline.InlineParsers.InsertBefore<LinkInlineParser>(new TaskMarkerInlineParser());
    }

    public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer) { }
}
