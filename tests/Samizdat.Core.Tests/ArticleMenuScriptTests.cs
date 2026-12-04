using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// Договор между темой и скриптами ядра: класс `article-menu` из layout.html, атрибут
/// `data-confirm` и окно вопроса `dialog.confirm`. Инфраструктуры тестов JavaScript
/// в репозитории нет, поведение проверяет живой прогон.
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
    public void Form_with_a_question_opens_the_dialog_before_it_goes()
    {
        var forms = Script("forms.js");

        Assert.Matches(@"getAttribute\(""data-confirm""\)[\s\S]{0,80}preventDefault\(\)[\s\S]{0,40}ask\(form, question\)", forms);
        Assert.Contains("getAttribute(\"data-confirm-cancel\")", forms);
        Assert.Contains("showModal()", forms);
        // Подтверждение уходит мимо события submit: второго вопроса не будет.
        Assert.Matches(@"\.confirm-ok""\)\)[\s\S]{0,200}\.submit\(\)", forms);
        // Своё окно есть, системное больше не нужно.
        Assert.DoesNotContain("window.confirm", forms);
    }
}
