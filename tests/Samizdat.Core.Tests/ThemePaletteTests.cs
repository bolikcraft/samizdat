using System.Text.RegularExpressions;
using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// <summary>
/// Палитра тёмной схемы: поверхности берут значения Obsidian, чтобы страница не отличалась
/// по цвету от заметки в нём.
/// </summary>
public class ThemePaletteTests
{
    static string Style => new EmbeddedThemeSource().ReadText("assets/style.css")!;

    // Фон, код, подсветка строк наведения (--callout) и линии — из тёмной палитры Obsidian:
    // --background-primary, --background-primary-alt и --background-modifier-border. Приглушённый
    // текст светлее прежнего: на этом фоне он держит 4.5:1 на стекле поверх светлого снимка.
    static readonly (string Name, string Value)[] Surfaces =
    [
        ("--bg", "#1c1c1c"),
        ("--muted", "#b3b3b3"),
        ("--line", "#333333"),
        ("--callout", "#232323"),
        ("--code-bg", "#232323"),
        ("--panel", "rgba(28, 28, 28, 0.86)"),
        ("--panel-solid", "#1c1c1c"),
    ];

    // Палитра написана дважды: «как в системе» при тёмной системе и явная «тёмная».
    [Theory]
    [InlineData(":root:not([data-color-scheme=\"light\"])")]
    [InlineData(":root[data-color-scheme=\"dark\"]")]
    public void Dark_surfaces_take_their_colors_from_Obsidian(string selector)
    {
        // У селектора есть ещё блок с акцентом в @supports: палитра — тот, где есть --panel-solid.
        var palette = Regex.Matches(Style, Regex.Escape(selector) + @"\s*\{([^}]*)\}")
            .Select(match => match.Groups[1].Value)
            .Single(block => block.Contains("--panel-solid"));

        foreach (var (name, value) in Surfaces)
            Assert.Matches($@"{name}:\s*{Regex.Escape(value)};", palette);
    }
}
