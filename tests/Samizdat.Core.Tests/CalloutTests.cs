using Samizdat.Core.Rendering;

namespace Samizdat.Core.Tests;

public class CalloutTests
{
    readonly ArticleRenderer renderer = new();

    string Render(string markdown) => renderer.Render(markdown, "s", NoArticles.Instance);

    [Fact]
    public void Note_callout_has_class_and_body()
    {
        var html = Render("> [!note]\n> текст\n");

        Assert.Contains("class=\"callout callout-note\"", html);
        Assert.Contains("текст", html);
        Assert.DoesNotContain("[!note]", html);
    }

    [Fact]
    public void Title_after_type_becomes_header()
    {
        var html = Render("> [!warning] Осторожно\n> текст\n");

        Assert.Contains("class=\"callout callout-warning\"", html);
        Assert.Contains("<div class=\"callout-title\">Осторожно</div>", html);
    }

    [Fact]
    public void Type_without_title_uses_type_name_as_header()
    {
        var html = Render("> [!tip]\n> текст\n");

        Assert.Contains("<div class=\"callout-title\">Tip</div>", html);
    }

    [Fact]
    public void Unknown_type_still_renders_as_callout()
        => Assert.Contains("callout-cite", Render("> [!cite] Источник\n> текст\n"));

    [Fact]
    public void Plain_quote_stays_a_quote()
    {
        var html = Render("> обычная цитата\n");

        Assert.Contains("<blockquote>", html);
        Assert.DoesNotContain("callout", html);
    }

    [Fact]
    public void Markdown_inside_callout_is_rendered()
    {
        var html = Render("> [!note] Т\n> **жирный** и [[нет]]\n");

        Assert.Contains("<strong>жирный</strong>", html);
    }

    [Fact]
    public void Callout_nested_inside_callout_keeps_both_bodies()
    {
        var html = Render("> [!note] Снаружи\n> внешний текст\n>\n> > [!tip] Внутри\n> > внутренний текст\n");

        Assert.Contains("class=\"callout callout-note\"", html);
        Assert.Contains("class=\"callout callout-tip\"", html);
        Assert.Contains("внешний текст", html);
        Assert.Contains("внутренний текст", html);
        Assert.DoesNotContain("[!note]", html);
        Assert.DoesNotContain("[!tip]", html);
    }

    [Fact]
    public void Callout_nested_inside_plain_quote_keeps_both()
    {
        var html = Render("> обычная\n>\n> > [!note] Вложенный\n> > текст\n");

        Assert.Contains("<blockquote>", html);
        Assert.Contains("class=\"callout callout-note\"", html);
        Assert.Contains("обычная", html);
        Assert.Contains("текст", html);
    }
    [Fact]
    public void Collapsed_callout_is_a_closed_details()
    {
        var html = Render("> [!info]- Свёрнутый\n> текст\n");

        Assert.Contains("<details class=\"callout callout-info is-collapsible is-collapsed\">", html);
        Assert.Contains("<summary class=\"callout-title\">Свёрнутый</summary>", html);
        Assert.Contains("<div class=\"callout-body\">", html);
    }

    [Fact]
    public void Expanded_callout_is_an_open_details()
    {
        var html = Render("> [!info]+ Развёрнутый\n> текст\n");

        Assert.Contains("<details class=\"callout callout-info is-collapsible\" open", html);
        Assert.Contains("<summary class=\"callout-title\">Развёрнутый</summary>", html);
    }

    [Fact]
    public void Callout_without_a_fold_sign_stays_a_div()
        => Assert.Contains("<div class=\"callout callout-note\">", Render("> [!note] Заголовок\n> текст\n"));

    [Fact]
    public void Fold_sign_after_a_cyrillic_kind_is_still_a_callout()
        => Assert.Contains("<summary class=\"callout-title\">Заголовок</summary>", Render("> [!заметка]- Заголовок\n> текст\n"));

}
