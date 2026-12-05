using System.Text.RegularExpressions;
using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// Договор сворачивания разделов: скрипт помечает заголовок и элементы раздела, состояние
/// лежит в localStorage. Инфраструктуры тестов JavaScript в репозитории нет, поведение
/// проверяет живой прогон.
public class FoldingScriptTests
{
    static string Script(string name) => new EmbeddedThemeSource("app").ReadText($"assets/{name}")!;

    [Fact]
    public void Heading_click_toggles_the_section_and_saves_it()
    {
        var script = Script("folding.js");
        Assert.NotNull(script);

        Assert.Contains("samizdat:folds", script);
        Assert.Contains("location.pathname", script);
        Assert.Contains("is-folded", script);
        Assert.Contains("is-collapsed", script);
        Assert.Contains("setAttribute(\"aria-expanded\"", script);
        Assert.Contains("closest(\"a[href], button, input, select, textarea, label, summary\")", script);
    }

    [Fact]
    public void Headings_start_from_the_second_level()
    {
        var script = Script("folding.js");
        Assert.NotNull(script);

        Assert.Contains("h2, h3, h4, h5, h6", script);
        Assert.Contains(@"/^H[1-6]$/", script);
    }

    [Fact]
    public void Saved_state_is_dropped_when_the_article_has_no_such_headings()
    {
        var script = Script("folding.js");
        Assert.NotNull(script);

        // Тело applyFolding: до следующей функции на верхнем уровне IIFE.
        var start = script.IndexOf("function applyFolding(", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var end = script.IndexOf("\n  function ", start + 1, StringComparison.Ordinal);
        var body = end > start ? script[start..end] : script[start..];

        Assert.Contains("delete", body);
        Assert.Contains("getElementById", body);
        Assert.Contains("setItem", script);
    }

    [Fact]
    public void Hash_link_unfolds_the_sections_above_the_target_and_drops_them_from_the_state()
    {
        var script = Script("folding.js");
        Assert.NotNull(script);

        var start = script.IndexOf("function openAbove(", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var end = script.IndexOf("\n  function ", start + 1, StringComparison.Ordinal);
        var body = end > start ? script[start..end] : script[start..];

        Assert.Contains("is-folded", body);
        Assert.Contains("expand(", body);
        Assert.Contains("splice", body);
        Assert.Contains("writeState(state)", body);
    }

    [Fact]
    public void Section_ends_with_a_heading_of_the_same_or_higher_level()
    {
        var script = Script("folding.js");
        Assert.NotNull(script);

        var start = script.IndexOf("function forEachSectionElement(", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var end = script.IndexOf("\n  function ", start + 1, StringComparison.Ordinal);
        var body = end > start ? script[start..end] : script[start..];

        Assert.Contains("ANY_HEADING.test", body);
        Assert.Contains("level(element) <= level(heading)", body);
        // Дочерний раздел, свёрнутый сам, остаётся свёрнутым внутри родителя.
        Assert.Contains("is-collapsed", body);
    }

    [Fact]
    public void Soft_navigation_applies_the_saved_state()
    {
        var navigation = Script("navigation.js");
        Assert.NotNull(navigation);
        var start = navigation.IndexOf("function swap(", StringComparison.Ordinal);
        var end = navigation.IndexOf("function markCurrent", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        var body = navigation[start..end];

        var highlight = body.IndexOf("highlightCode", StringComparison.Ordinal);
        var folding = body.IndexOf("window.applyFolding()", StringComparison.Ordinal);
        Assert.True(highlight >= 0 && folding > highlight);
    }

    [Fact]
    public void Hash_link_opens_the_folded_sections()
    {
        var script = Script("folding.js");
        Assert.NotNull(script);

        // На document событие не приходит: щелчок по якорю в статье не разворачивал раздел.
        Assert.Contains("window.addEventListener(\"hashchange\"", script);
        Assert.Contains(".contains(", script);
        Assert.Contains("scrollIntoView", script);

        // Цель — сам свёрнутый заголовок: он не имеет is-folded, различаем по is-collapsed.
        var start = script.IndexOf("function openAbove(", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var end = script.IndexOf("\n  function ", start + 1, StringComparison.Ordinal);
        var body = end > start ? script[start..end] : script[start..];
        Assert.Contains("is-collapsed", body);
    }
}
