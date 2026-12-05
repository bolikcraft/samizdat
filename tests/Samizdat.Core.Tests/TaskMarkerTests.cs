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
    [InlineData("x")]
    [InlineData("X")]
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

    [Fact]
    public void Empty_task_is_not_checked_and_keeps_the_space_in_data_task()
    {
        var html = renderer.Render("- [ ] текст", "s", NoArticles.Instance);

        Assert.Contains("data-task=\" \"", html);
        Assert.DoesNotContain("checked", html);
        Assert.Contains("class=\"task-list-item\"", html);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("X")]
    [InlineData(" ")]
    public void Marker_in_the_middle_of_a_line_stays_text_for_any_symbol(string symbol)
    {
        var html = renderer.Render($"- текст [{symbol}] дальше", "s", NoArticles.Instance);

        Assert.Contains($"[{symbol}] дальше", html);
        Assert.DoesNotContain("checkbox", html);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("?")]
    public void Task_list_gets_the_class_of_a_task_list(string symbol)
    {
        var html = renderer.Render($"- [{symbol}] текст", "s", NoArticles.Instance);

        Assert.Contains("class=\"contains-task-list\"", html);
    }

    [Fact]
    public void Heading_inside_a_list_item_stays_text()
    {
        var html = renderer.Render("- # [x] Заголовок", "s", NoArticles.Instance);

        Assert.Contains("[x]", html);
        Assert.DoesNotContain("checkbox", html);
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
