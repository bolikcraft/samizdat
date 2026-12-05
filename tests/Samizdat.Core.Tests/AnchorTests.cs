using System.Text.RegularExpressions;
using Samizdat.Core.Rendering;

namespace Samizdat.Core.Tests;

/// Ссылки на разделы и блоки: id заголовков из кириллицы, идентификаторы блоков, `\|` в таблицах.
public class AnchorTests
{
    readonly ArticleRenderer renderer = new();
    static readonly IArticleLookup Notes = new FakeArticles(("Заметка", "zametka"));

    [Fact]
    public void Heading_with_cyrillic_text_gets_a_slug_id()
        => Assert.Contains("<h2 id=\"привет-мир\">Привет мир</h2>", renderer.Render("## Привет мир", "s", NoArticles.Instance));

    [Fact]
    public void Punctuation_is_dropped_and_a_repeat_gets_a_number()
    {
        var html = renderer.Render("## Заголовок. Второй!\n\n## Заголовок второй\n\n## ---", "s", NoArticles.Instance);

        Assert.Contains("<h2 id=\"заголовок-второй\">", html);
        Assert.Contains("<h2 id=\"заголовок-второй-1\">", html);
        Assert.Contains("<h2 id=\"section\">", html);
    }

    [Fact]
    public void Dash_runs_collapse_and_edge_dashes_are_cut()
    {
        var html = renderer.Render("## Заголовок - Второй\n\n## -Край-\n\n## ___", "s", NoArticles.Instance);

        Assert.Contains("<h2 id=\"заголовок-второй\">", html);
        Assert.Contains("<h2 id=\"край\">", html);
        Assert.Contains("<h2 id=\"___\">", html);
    }

    [Fact]
    public void Link_to_a_heading_of_the_same_article_points_to_its_id()
        => Assert.Contains("<a href=\"#привет-мир\">к разделу</a>", renderer.Render("[[#Привет мир|к разделу]]", "s", NoArticles.Instance));

    [Fact]
    public void Link_to_a_block_of_the_same_article_points_to_it()
        => Assert.Contains("<a href=\"#^abc123\">", renderer.Render("[[#^abc123]]", "s", NoArticles.Instance));

    [Fact]
    public void Link_to_a_heading_of_another_article_keeps_the_anchor()
        => Assert.Contains("<a href=\"/zametka#раздел\">", renderer.Render("[[Заметка#Раздел]]", "s", Notes));

    [Fact]
    public void Wiki_link_with_a_label_survives_an_escaped_pipe_in_a_table()
    {
        var html = renderer.Render("| Колонка |\n| - |\n| [[Заметка\\|подпись]] |", "s", Notes);

        Assert.Contains("<a href=\"/zametka\">подпись</a>", html);
    }

    [Fact]
    public void Block_id_leaves_the_text_and_becomes_the_id_of_the_paragraph()
        => Assert.Contains("<p id=\"^abc123\">", renderer.Render("Текст абзаца. ^abc123", "s", NoArticles.Instance));

    [Fact]
    public void Block_id_of_an_item_with_one_paragraph_becomes_the_id_of_the_item()
        => Assert.Contains("<li id=\"^item1\">", renderer.Render("- пункт списка ^item1", "s", NoArticles.Instance));

    [Fact]
    public void Block_id_stays_text_without_a_space_before_it()
        => Assert.Contains("текст^abc123", renderer.Render("текст^abc123", "s", NoArticles.Instance));

    [Fact]
    public void Block_id_stays_text_in_a_table_and_in_a_heading()
    {
        var html = renderer.Render("| Колонка |\n| - |\n| текст ^abc123 |\n\n## Заголовок ^abc123", "s", NoArticles.Instance);

        Assert.Equal(2, Regex.Matches(html, @"\^abc123").Count);
        Assert.DoesNotContain("id=\"^abc123\"", html);
    }

    [Fact]
    public void Index_does_not_get_the_block_id()
        => Assert.DoesNotContain("abc123", PlainText.Extract("Текст абзаца. ^abc123"));
}
