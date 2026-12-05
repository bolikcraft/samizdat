using System.Text.RegularExpressions;
using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// Стили темы без комментариев, объявления правил по селектору и значение переменной.
/// Для тестов вида.
public static class StyleSheet
{
    public static string Css => Regex.Replace(
        new EmbeddedThemeSource().ReadText("assets/style.css")!, @"/\*.*?\*/", "", RegexOptions.Singleline);

    /// Объявления всех правил, в списке селекторов которых стоит данный селектор.
    public static string Rules(string selector) =>
        string.Concat(Regex.Matches(Css, @"([^{}]+)\{([^{}]*)\}")
            .Where(match => match.Groups[1].Value.Split(',').Select(item => item.Trim()).Contains(selector))
            .Select(match => match.Groups[2].Value));

    /// Значение переменной из объявлений, например `--code-pink: #c8367c;`.
    public static string Value(string declarations, string variable) =>
        Regex.Match(declarations, Regex.Escape(variable) + @":\s*(#[0-9a-f]{6});").Groups[1].Value;
}
