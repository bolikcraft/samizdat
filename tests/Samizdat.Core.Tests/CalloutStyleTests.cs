using System.Text.RegularExpressions;
using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// <summary>
/// Врезки выглядят как в Obsidian: без рамки и полосы, подложка — 10 % цвета типа, заголовок
/// цветом типа с иконкой.
/// </summary>
public class CalloutStyleTests
{
    // Комментарии выброшены: запятая в комментарии перед правилом ломала бы список селекторов.
    static string Style => Regex.Replace(
        new EmbeddedThemeSource().ReadText("assets/style.css")!, @"/\*.*?\*/", "", RegexOptions.Singleline);

    // Объявления всех правил, в списке селекторов которых стоит данный селектор.
    static string Rules(string selector) =>
        string.Concat(Regex.Matches(Style, @"([^{}]+)\{([^{}]*)\}")
            .Where(match => match.Groups[1].Value.Split(',').Select(item => item.Trim()).Contains(selector))
            .Select(match => match.Groups[2].Value));

    // Цвета типов — из Obsidian: светлые из theme-light, тёмные из theme-dark.
    static readonly (string Variable, string Light, string Dark)[] TypeColors =
    [
        ("--callout-blue", "#086ddd", "#027aff"),
        ("--callout-cyan", "#00bfbc", "#53dfdd"),
        ("--callout-green", "#08b94e", "#44cf6e"),
        ("--callout-orange", "#ec7500", "#e9973f"),
        ("--callout-red", "#e93147", "#fb464c"),
        ("--callout-purple", "#7852ee", "#a882ff"),
    ];

    // Тип и его синонимы из Obsidian: цвет и иконка. Note и неизвестный тип берут правило .callout.
    public static readonly TheoryData<string, string, string> Types = new()
    {
        { "", "--callout-blue", "--icon-pencil" },
        { "info", "--callout-blue", "--icon-info" },
        { "todo", "--callout-blue", "--icon-check-circle" },
        { "abstract", "--callout-cyan", "--icon-clipboard" },
        { "summary", "--callout-cyan", "--icon-clipboard" },
        { "tldr", "--callout-cyan", "--icon-clipboard" },
        { "tip", "--callout-cyan", "--icon-flame" },
        { "hint", "--callout-cyan", "--icon-flame" },
        { "important", "--callout-cyan", "--icon-flame" },
        { "success", "--callout-green", "--icon-check" },
        { "check", "--callout-green", "--icon-check" },
        { "done", "--callout-green", "--icon-check" },
        { "question", "--callout-orange", "--icon-help" },
        { "help", "--callout-orange", "--icon-help" },
        { "faq", "--callout-orange", "--icon-help" },
        { "warning", "--callout-orange", "--icon-warning" },
        { "caution", "--callout-orange", "--icon-warning" },
        { "attention", "--callout-orange", "--icon-warning" },
        { "failure", "--callout-red", "--icon-x" },
        { "fail", "--callout-red", "--icon-x" },
        { "missing", "--callout-red", "--icon-x" },
        { "danger", "--callout-red", "--icon-zap" },
        { "error", "--callout-red", "--icon-zap" },
        { "bug", "--callout-red", "--icon-bug" },
        { "example", "--callout-purple", "--icon-list" },
        { "cite", "#9e9e9e", "--icon-quote" },
        { "quote", "#9e9e9e", "--icon-quote" },
    };

    [Fact]
    public void Callout_is_tinted_with_ten_percent_of_its_type_color_and_has_no_left_stripe()
    {
        Assert.Matches(@"background:\s*color-mix\(in srgb,\s*var\(--callout-color\)\s*10%,\s*transparent\)", Rules(".callout"));
        Assert.DoesNotMatch(@"border-left", Rules(".callout"));
    }

    [Fact]
    public void Title_is_bold_and_painted_with_the_type_color()
    {
        Assert.Matches(@"color:\s*var\(--callout-color\)", Rules(".callout-title"));
        Assert.Matches(@"font-weight:\s*700", Rules(".callout-title"));
    }

    // Иконка — маска, окрашенная цветом заголовка. Правило лежит в @supports: браузер без масок
    // показывает врезку без иконки, а не с залитым квадратом.
    [Fact]
    public void Icon_is_a_mask_painted_by_the_title_color()
    {
        Assert.Matches(@"mask:\s*var\(--callout-icon\)", Rules(".callout-title::before"));
        Assert.Matches(@"background:\s*currentColor", Rules(".callout-title::before"));
    }

    [Theory]
    [MemberData(nameof(Types))]
    public void Type_takes_its_color_and_icon_from_Obsidian(string type, string color, string icon)
    {
        var declarations = Rules(type.Length == 0 ? ".callout" : $".callout-{type}");

        Assert.Matches($@"--callout-color:\s*var\({Regex.Escape(color)}\)|--callout-color:\s*{Regex.Escape(color)};", declarations);
        Assert.Matches($@"--callout-icon:\s*var\({Regex.Escape(icon)}\)", declarations);
    }

    [Theory]
    [InlineData(":root", "Light")]
    [InlineData(":root:not([data-color-scheme=\"light\"])", "Dark")]
    [InlineData(":root[data-color-scheme=\"dark\"]", "Dark")]
    public void Type_colors_are_the_Obsidian_ones_in_both_schemes(string selector, string scheme)
    {
        var palette = Rules(selector);

        foreach (var (variable, light, dark) in TypeColors)
            Assert.Matches($@"{Regex.Escape(variable)}:\s*{Regex.Escape(scheme == "Light" ? light : dark)};", palette);
    }
    [Fact]
    public void Collapsible_title_has_no_list_marker_and_gets_a_chevron()
    {
        Assert.Matches(@"list-style:\s*none", Rules(".callout summary.callout-title"));
        Assert.Matches(@"mask:\s*var\(--icon-chevron\)", Rules(".callout summary.callout-title::after"));
        Assert.Matches(@"transform:\s*rotate\(90deg\)", Rules(".callout[open] summary.callout-title::after"));
    }

    // Иконки — файлы темы: страница запрещает картинки data: (ThemeImagePolicyTests), и на каждую
    // переменную должен лежать свой файл. Нет файла — браузер оставляет пустое место вместо иконки.
    [Fact]
    public void Every_icon_variable_is_a_file_of_the_theme()
    {
        var theme = new EmbeddedThemeSource();
        var names = Regex.Matches(Style, @"var\((--icon-[a-z-]+)\)").Select(match => match.Groups[1].Value).Distinct().ToList();

        Assert.NotEmpty(names);
        foreach (var name in names)
        {
            var file = Regex.Match(Style, $@"{Regex.Escape(name)}:\s*url\(""/assets/([^""]+)""\)").Groups[1].Value;

            Assert.NotEqual("", file);
            Assert.NotNull(theme.OpenRead($"assets/{file}"));
        }
    }
}
