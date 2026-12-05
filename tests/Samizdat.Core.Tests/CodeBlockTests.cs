using Markdig;
using Markdig.Renderers;
using Markdig.Syntax;
using Samizdat.Core.Rendering;

namespace Samizdat.Core.Tests;

/// Блок кода: класс языка строчными, заголовок блока — в обёртке, без серверной подсветки.
public class CodeBlockTests
{
    readonly ArticleRenderer renderer = new();

    string Render(string markdown) => renderer.Render(markdown, "s", NoArticles.Instance);

    [Fact]
    public void Language_name_is_lowercased()
        => Assert.Contains("<pre><code class=\"language-bash\">ls\n</code></pre>", Render("```Bash\nls\n```"));

    [Theory]
    [InlineData("json title=\"manifest.json\"", "json", "manifest.json")]
    [InlineData("js title='app.js'", "js", "app.js")]
    public void Title_after_the_language_becomes_a_caption(string info, string language, string title)
    {
        var html = Render($"```{info}\nx\n```");

        Assert.Contains($"<div class=\"code-block\"><div class=\"code-title\">{title}</div><pre><code class=\"language-{language}\">", html);
        Assert.Contains("</code></pre></div>", html);
    }

    [Fact]
    public void Block_without_a_title_has_no_wrapper()
    {
        var html = Render("```bash\nls\n```");

        Assert.DoesNotContain("code-block", html);
        Assert.DoesNotContain("code-title", html);
    }

    [Fact]
    public void Quote_in_the_language_name_is_escaped()
    {
        // Рендер без чистильщика: до него атрибут тоже обязан быть корректным.
        using var writer = new StringWriter();
        var html = new HtmlRenderer(writer);
        SharedPipeline.Builder().Build().Setup(html);
        var renderers = html.ObjectRenderers;
        var fenced = renderers.First(item => item.Accept(html, typeof(FencedCodeBlock)));
        renderers[renderers.IndexOf(fenced)] = new ArticleCodeRenderer();
        html.Render(Markdig.Markdown.Parse("```a\"onload=\"x\nx\n```", IndexPipeline.Instance));

        Assert.Contains("<pre><code class=\"language-a&quot;onload=&quot;x\">", writer.ToString());
    }

    [Fact]
    public void Indented_code_block_stays_plain_code()
    {
        var html = Render("    строка с отступом\n    вторая строка");

        Assert.Contains("<pre><code>строка с отступом\nвторая строка\n</code></pre>", html);
        Assert.DoesNotContain("language-", html);
    }

    [Fact]
    public void Other_attributes_after_the_language_are_ignored()
        => Assert.DoesNotContain("code-title", Render("```bash linenos=true\nls\n```"));

    [Fact]
    public void Code_keeps_its_special_characters()
        => Assert.Contains("&lt;b&gt; &amp;", Render("```html\n<b> &\n```"));
}
