using Markdig;
using Samizdat.Core.Rendering;

namespace Samizdat.Core.Tests;

/// Markdown-ссылка на заметку ведёт на статью, а не на 404, и даёт обратную ссылку.
public class NoteLinkTests
{
    readonly ArticleRenderer renderer = new();
    static readonly IArticleLookup Notes = new FakeArticles(("Заметка", "zametka"), ("Моя заметка", "moya-zametka"));

    [Fact]
    public void Markdown_link_to_a_note_points_to_the_article()
        => Assert.Contains("<a href=\"/zametka\">текст</a>", renderer.Render("[текст](Заметка.md)", "s", Notes));

    [Fact]
    public void Link_with_a_folder_and_an_anchor_points_to_the_section()
        => Assert.Contains("<a href=\"/zametka#%D1%80%D0%B0%D0%B7%D0%B4%D0%B5%D0%BB\">", renderer.Render("[текст](папка/Заметка.md#Раздел)", "s", Notes));

    [Fact]
    public void Encoded_space_in_the_path_is_decoded()
        => Assert.Contains("<a href=\"/moya-zametka\">", renderer.Render("[текст](Моя%20заметка.md)", "s", Notes));

    [Fact]
    public void Markdown_link_to_a_heading_gets_the_same_id_as_the_heading()
        => Assert.Contains("<a href=\"#%D0%BF%D1%80%D0%B8%D0%B2%D0%B5%D1%82-%D0%BC%D0%B8%D1%80\">", renderer.Render("## Привет мир\n\n[к разделу](#Привет%20мир)", "s", Notes));

    [Fact]
    public void Markdown_link_to_a_missing_heading_stays_a_link()
        => Assert.Contains("<a href=\"#%D0%BD%D0%B5%D1%82-%D1%82%D0%B0%D0%BA%D0%BE%D0%B3%D0%BE-%D1%80%D0%B0%D0%B7%D0%B4%D0%B5%D0%BB%D0%B0\">", renderer.Render("[текст](#Нет%20такого%20раздела)", "s", Notes));

    [Fact]
    public void Link_to_the_same_article_with_an_anchor_has_no_article_prefix()
        => Assert.Contains("<a href=\"#%D1%80%D0%B0%D0%B7%D0%B4%D0%B5%D0%BB\">", renderer.Render("[текст](Заметка.md#Раздел)", "zametka", Notes));

    [Fact]
    public void Link_to_the_same_article_without_an_anchor_keeps_the_article_address()
        => Assert.Contains("<a href=\"/zametka\">", renderer.Render("[см](Заметка.md)", "zametka", Notes));

    [Fact]
    public void Link_to_a_note_that_is_not_on_the_server_stays_plain_text()
    {
        var html = renderer.Render("[текст](Нет.md)", "s", NoArticles.Instance);

        Assert.DoesNotContain("<a", html);
        Assert.Contains("текст", html);
    }

    [Fact]
    public void Link_without_the_md_extension_stays_as_it_is()
        => Assert.Contains("href=\"drugaya\"", renderer.Render("[текст](drugaya)", "s", Notes));

    [Fact]
    public void Links_with_a_scheme_or_a_leading_slash_stay_as_they_are()
    {
        Assert.Contains("href=\"https://example.md/x\"", renderer.Render("[текст](https://example.md/x)", "s", Notes));
        Assert.Contains("href=\"/settings\"", renderer.Render("[текст](/settings)", "s", Notes));
        Assert.Contains("href=\"mailto:a@b.md\"", renderer.Render("[письмо](mailto:a@b.md)", "s", Notes));
    }

    [Fact]
    public void Markdown_link_to_a_note_counts_as_a_link_target()
    {
        var document = Markdig.Markdown.Parse("[текст](Заметка.md)", IndexPipeline.Instance);

        Assert.Contains("Заметка", WikiLinks.Targets(document));
    }
}
