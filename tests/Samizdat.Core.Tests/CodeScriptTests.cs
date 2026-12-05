using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// Договор подсветки кода: библиотека грузится с сайта по необходимости,
/// мягкий переход зовёт её снова.
public class CodeScriptTests
{
    static string Script(string name) => new EmbeddedThemeSource("app").ReadText($"assets/{name}")!;

    [Fact]
    public void Highlight_script_loads_the_library_once_and_skips_unknown_languages()
    {
        var script = Script("highlight.js");

        Assert.Contains("/_app/vendor/highlight.min.js", script);
        Assert.Contains("getLanguage", script);
        Assert.Contains("window.highlightCode", script);
    }

    [Fact]
    public void Soft_navigation_runs_the_highlighter_again()
    {
        var navigation = Script("navigation.js");
        var start = navigation.IndexOf("function swap(", StringComparison.Ordinal);
        var end = navigation.IndexOf("function markCurrent", StringComparison.Ordinal);
        var body = navigation[start..end];

        Assert.Contains("window.highlightCode", body);
    }

    [Fact]
    public void Formula_script_strips_the_delimiters_and_marks_the_result()
    {
        var script = Script("formulas.js");

        Assert.Contains("/_app/vendor/katex/katex.min.js", script);
        Assert.Contains("/_app/vendor/katex/katex.min.css", script);
        Assert.Contains("throwOnError: false", script);
        Assert.Contains("\"done\"", script);
        Assert.Contains("\"error\"", script);
        Assert.Contains("window.drawFormulas", script);
    }

    [Fact]
    public void Soft_navigation_runs_formulas_again()
    {
        var navigation = Script("navigation.js");
        var start = navigation.IndexOf("function swap(", StringComparison.Ordinal);
        var end = navigation.IndexOf("function markCurrent", StringComparison.Ordinal);
        var body = navigation[start..end];

        Assert.Contains("window.drawFormulas", body);
    }
}
