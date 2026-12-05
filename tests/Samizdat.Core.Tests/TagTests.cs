using Samizdat.Core.Rendering;

namespace Samizdat.Core.Tests;

/// Тег — плашка. Кто может искать, получает ссылку на поиск по тексту тега.
public class TagTests
{
    readonly ArticleRenderer renderer = new();

    [Fact]
    public void Tag_with_access_to_the_search_becomes_a_link()
    {
        var html = renderer.Render("метка #проба", "s", new FakeArticles());

        Assert.Contains("<a class=\"tag\" href=\"/search?q=%D0%BF%D1%80%D0%BE%D0%B1%D0%B0\">#проба</a>", html);
    }

    [Fact]
    public void Tag_without_access_to_the_search_stays_a_pill_without_a_link()
        => Assert.Contains("<span class=\"tag\">#проба</span>", renderer.Render("метка #проба", "s", NoArticles.Instance));

    [Fact]
    public void Nested_and_hyphenated_tags_keep_their_shape()
    {
        var html = renderer.Render("#проба/разметка и #проба-тест", "s", NoArticles.Instance);

        Assert.Contains("<span class=\"tag\">#проба/разметка</span>", html);
        Assert.Contains("<span class=\"tag\">#проба-тест</span>", html);
    }

    [Fact]
    public void Sharp_after_letters_or_digits_and_digits_only_are_not_tags()
    {
        var html = renderer.Render("C# и номер #123", "s", NoArticles.Instance);

        Assert.DoesNotContain("class=\"tag\"", html);
    }

    [Fact]
    public void Escaped_sharp_is_not_a_tag()
        => Assert.DoesNotContain("class=\"tag\"", renderer.Render("знак \\#не-тег", "s", NoArticles.Instance));

    [Fact]
    public void Tag_inside_a_link_text_stays_text()
    {
        var html = renderer.Render("[текст #тег](https://example.com)", "s", new FakeArticles());

        Assert.DoesNotContain("class=\"tag\"", html);
        Assert.Contains("#тег", html);
    }

    [Fact]
    public void Punctuation_after_a_tag_stays_outside()
        => Assert.Contains("<span class=\"tag\">#тег</span>.", renderer.Render("в конце #тег.", "s", NoArticles.Instance));

    [Fact]
    public void Sharp_in_code_stays_text()
    {
        Assert.Contains("#тег", renderer.Render("`#тег`", "s", NoArticles.Instance));
        Assert.Contains("#тег", renderer.Render("```\n#тег\n```", "s", NoArticles.Instance));
    }

    [Fact]
    public void Index_gets_the_tag_text()
        => Assert.Contains("#проба", PlainText.Extract("метка #проба"));
}
