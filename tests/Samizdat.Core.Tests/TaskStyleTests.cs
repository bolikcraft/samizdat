using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// Задача выглядит как в Obsidian: без точки списка, со своим флажком.
public class TaskStyleTests
{
    [Fact]
    public void Task_item_has_no_list_marker()
        => Assert.Matches(@"list-style:\s*none", StyleSheet.Rules("main article li.task-list-item"));

    [Fact]
    public void Checkbox_drops_the_system_look()
    {
        var declarations = StyleSheet.Rules("main article input[type=\"checkbox\"]");

        Assert.Matches(@"appearance:\s*none", declarations);
        Assert.Matches(@"border:\s*1px solid var\(--muted\)", declarations);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("X")]
    public void Done_task_is_struck_through_and_muted(string symbol)
    {
        var declarations = StyleSheet.Rules(
            $"main article li.task-list-item:has(input[data-task=\"{symbol}\"])");

        Assert.Matches(@"text-decoration:\s*line-through", declarations);
        Assert.Matches(@"color:\s*var\(--muted\)", declarations);
    }

    [Fact]
    public void Checked_checkbox_is_painted_with_the_accent_and_gets_a_check_mark()
    {
        Assert.Matches(@"background-color:\s*var\(--accent\)", StyleSheet.Rules("main article input[type=\"checkbox\"]:checked"));
        Assert.Matches(@"mask:\s*url\(""/assets/callout-icons/check\.svg""\)",
            StyleSheet.Rules("main article input[type=\"checkbox\"]:checked::after"));
    }
}
