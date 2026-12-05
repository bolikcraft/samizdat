using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using System.Text.RegularExpressions;

namespace Samizdat.Core.Rendering;

/// Блок кода: класс языка строчными, без подсветки — её делает app/assets/highlight.js.
/// С заголовком (title="…") блок обёрнут в div.code-block с подписью.
public sealed class ArticleCodeRenderer : CodeBlockRenderer
{
    protected override void Write(HtmlRenderer renderer, CodeBlock block)
    {
        // Блок с отступом пишет штатный рендерер: у него нет ни языка, ни аргументов.
        if (block is not FencedCodeBlock fenced)
        {
            base.Write(renderer, block);
            return;
        }
        var title = CodeTitle.Parse(fenced.Arguments);

        if (title is not null)
        {
            renderer.Write("<div class=\"code-block\"><div class=\"code-title\">");
            renderer.WriteEscape(title);
            renderer.Write("</div>");
        }
        renderer.Write("<pre><code");
        if (!string.IsNullOrEmpty(fenced.Info))
        {
            renderer.Write(" class=\"language-");
            renderer.WriteEscape(fenced.Info.ToLowerInvariant());
            renderer.Write("\"");
        }
        renderer.Write(">");
        renderer.WriteLeafRawLines(block, writeEndOfLines: true, escape: true, softEscape: true);
        renderer.Write("</code></pre>");
        if (title is not null) renderer.Write("</div>");
        renderer.WriteLine();
    }
}

/// Заголовок блока кода: title="…" или title='…' после имени языка.
public static class CodeTitle
{
    public static string? Parse(string? arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments)) return null;
        var match = Regex.Match(arguments, @"title=([""'])(.*?)\1");
        return match.Success ? match.Groups[2].Value : null;
    }
}
