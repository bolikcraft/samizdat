using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// Договор между темой и скриптами ядра: класс `article-menu` из layout.html и атрибут
/// `data-confirm` из формы удаления. Инфраструктуры тестов JavaScript в репозитории нет,
/// поведение проверяет живой прогон.
public class ArticleMenuScriptTests
{
    static string Script(string name) => new EmbeddedThemeSource("app").ReadText($"assets/{name}")!;

    [Fact]
    public void Soft_navigation_takes_the_menu_from_the_new_page()
    {
        var navigation = Script("navigation.js");

        // Тело swap: между ним и функцией ниже других функций нет.
        var start = navigation.IndexOf("function swap(", StringComparison.Ordinal);
        var end = navigation.IndexOf("function markCurrent", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        var body = navigation[start..end];

        Assert.Contains("swapMenu(page);", body);
        Assert.Contains("querySelector(\".article-menu\")", navigation);
        Assert.Contains("replaceWith", navigation);
    }

    [Fact]
    public void Form_with_a_question_asks_before_it_goes()
    {
        var forms = Script("forms.js");

        Assert.Contains("data-confirm", forms);
        Assert.Matches(@"getAttribute\(""data-confirm""\)[\s\S]{0,80}!window\.confirm\(question\)" +
            @"[\s\S]{0,60}preventDefault\(\)", forms);
    }
}
