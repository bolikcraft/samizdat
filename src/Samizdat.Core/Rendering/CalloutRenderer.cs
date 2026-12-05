using Markdig.Renderers;
using Markdig.Renderers.Html;

namespace Samizdat.Core.Rendering;

public sealed class CalloutRenderer : HtmlObjectRenderer<CalloutBlock>
{
    protected override void Write(HtmlRenderer renderer, CalloutBlock callout)
    {
        // Сворачивает без скрипта только details, поэтому врезка со знаком меняет тег.
        var tag = "div";
        var titleTag = "div";
        var foldClasses = "";
        var openAttribute = "";
        if (callout.Fold != CalloutFold.None)
        {
            tag = "details";
            titleTag = "summary";
            foldClasses = callout.Fold == CalloutFold.Collapsed ? " is-collapsible is-collapsed" : " is-collapsible";
            openAttribute = callout.Fold == CalloutFold.Expanded ? " open" : "";
        }

        renderer.Write("<").Write(tag).Write(" class=\"callout callout-").WriteEscape(callout.Kind)
            .Write(foldClasses).Write("\"").Write(openAttribute).Write(">");
        renderer.Write("<").Write(titleTag).Write(" class=\"callout-title\">");
        renderer.WriteEscape(callout.Title).Write("</").Write(titleTag).Write(">");
        renderer.Write("<div class=\"callout-body\">");
        renderer.WriteChildren(callout);
        renderer.Write("</div></").Write(tag).Write(">");
    }
}
