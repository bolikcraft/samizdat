using Samizdat.Core.Rendering;

namespace Samizdat.Core.Tests;

/// Как в Obsidian: любой одиночный символ в скобках делает элемент списка задачей, флажок отмечен.
public class TaskMarkerTests
{
    readonly ArticleRenderer renderer = new();

    [Theory]
    [InlineData("?")]
    [InlineData("!")]
    [InlineData("-")]
    [InlineData("/")]
    [InlineData("i")]
    [InlineData("I")]
    [InlineData("b")]
    [InlineData("f")]
    public void Any_single_symbol_makes_a_checked_task(string symbol)
    {
        var html = renderer.Render($"- [{symbol}] текст", "s", NoArticles.Instance);

        Assert.Contains("class=\"task-list-item\"", html);
        Assert.Contains("type=\"checkbox\"", html);
        Assert.Contains($"data-task=\"{symbol}\"", html);
        Assert.Contains("checked", html);
        Assert.DoesNotContain($"[{symbol}]", html);
    }

    [Theory]
    [InlineData("<")]
    [InlineData(">")]
    public void Angle_brackets_in_a_marker_never_land_raw_in_the_attribute(string symbol)
    {
        var html = renderer.Render($"- [{symbol}] текст", "s", NoArticles.Instance);

        Assert.Contains("data-task=\"", html);
        Assert.DoesNotContain("data-task=\"<\"", html);
        Assert.Contains("текст", html);
    }

    [Fact]
    public void Space_and_x_still_work_as_before()
    {
        Assert.DoesNotContain("checked", renderer.Render("- [ ] текст", "s", NoArticles.Instance));
        Assert.Contains("checked", renderer.Render("- [x] текст", "s", NoArticles.Instance));
        Assert.Contains("checked", renderer.Render("- [X] текст", "s", NoArticles.Instance));
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("x")]
    [InlineData("X")]
    public void Stock_task_symbols_carry_their_symbol_in_data_task(string symbol)
    {
        var html = renderer.Render($"- [{symbol}] текст", "s", NoArticles.Instance);

        Assert.Contains($"data-task=\"{symbol}\"", html);
        Assert.Equal(symbol != " ", html.Contains("checked"));
        Assert.Contains("class=\"task-list-item\"", html);
    }

    [Fact]
    public void X_in_the_middle_of_a_line_still_makes_a_checkbox_as_before()
    {
        var html = renderer.Render("- текст [x] дальше", "s", NoArticles.Instance);

        Assert.Contains("текст <input data-task=\"x\" disabled=\"disabled\" type=\"checkbox\" checked=\"checked\">",
            html);
        Assert.Contains("checked=\"checked\"> дальше", html);
        Assert.Contains("class=\"task-list-item\"", html);
    }

    [Fact]
    public void Index_gets_a_stock_task_text_without_the_marker()
    {
        var text = PlainText.Extract("- [x] сделано");

        Assert.Contains("сделано", text);
        Assert.DoesNotContain("[x]", text);
    }

    [Fact]
    public void Long_bracket_and_brackets_outside_a_list_stay_text()
    {
        Assert.Contains("[abc]", renderer.Render("- [abc] текст", "s", NoArticles.Instance));
        Assert.Contains("[?]", renderer.Render("[?] текст", "s", NoArticles.Instance));
    }

    [Fact]
    public void Marker_in_the_middle_of_a_line_stays_text()
        => Assert.Contains("[?]", renderer.Render("- текст [?] дальше", "s", NoArticles.Instance));

    [Fact]
    public void Marker_in_a_nested_item_works()
        => Assert.Contains("data-task=\"?\"", renderer.Render("- пункт\n  - [?] вложенный", "s", NoArticles.Instance));

    [Fact]
    public void Index_gets_the_task_text_without_the_marker()
    {
        var text = PlainText.Extract("- [?] вопрос");

        Assert.Contains("вопрос", text);
        Assert.DoesNotContain("[?]", text);
    }
}
