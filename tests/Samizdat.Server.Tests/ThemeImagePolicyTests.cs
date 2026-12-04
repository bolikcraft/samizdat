using System.Text.RegularExpressions;
using Samizdat.Core.Themes;

namespace Samizdat.Server.Tests;

/// <summary>
/// Стили темы не носят картинок, которые страница запрещает политикой.
/// </summary>
public class ThemeImagePolicyTests
{
    // Политика страницы (SecurityHeaders.PagePolicy) не пускает картинки data:. Браузер вырезает
    // такую картинку из стилей молча: маска-иконка становится прозрачной, ошибки в консоли нет.
    [Theory]
    [InlineData("assets/style.css")]
    [InlineData("assets/settings.css")]
    public void Theme_styles_have_no_data_images_while_the_page_policy_forbids_them(string path)
    {
        var css = new EmbeddedThemeSource().ReadText(path)!;
        var imageSources = Regex.Match(SecurityHeaders.PagePolicy, @"img-src ([^;]*)").Groups[1].Value;

        if (imageSources.Contains("data:")) return;
        Assert.DoesNotMatch(@"url\(\s*[""']?data:", css);
    }
}
