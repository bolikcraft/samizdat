using System.Text.RegularExpressions;
using Samizdat.Core.Rendering;

namespace Samizdat.Core.Tests;

/// Вставка заметки показывает её текст, раздел или блок прямо на странице.
public class NoteEmbedTests
{
    readonly ArticleRenderer renderer = new();
    static readonly IArticleLookup Notes = new FakeArticles(("Заметка", "zametka"));

    static IArticleReader Articles(params (string Slug, string Body)[] articles) => new Reader(articles);

    [Fact]
    public void Whole_note_embed_shows_its_text_as_a_block()
    {
        var html = renderer.Render("до\n\n![[Заметка]]\n\nпосле", "s", Notes,
                                   reader: Articles(("zametka", "текст чужой заметки")));

        Assert.Contains("<div class=\"embed\"><p>текст чужой заметки</p></div>", html);
        Assert.DoesNotContain("<p></p>", html);
    }

    [Fact]
    public void Paragraphs_inside_an_embed_in_a_list_item_keep_their_tags()
    {
        var html = renderer.Render("- ![[Заметка]]", "s", Notes,
                                   reader: Articles(("zametka", "первый абзац\n\nвторой абзац")));

        Assert.Contains("<div class=\"embed\"><p>первый абзац</p>\n<p>второй абзац</p></div>", html);
    }

    [Fact]
    public void Section_embed_stops_at_a_heading_of_the_same_or_a_higher_level()
    {
        const string body = "# Один\n\nтекст один\n\n## Два\n\nтекст два\n\n### Три\n\nтекст три\n\n## Четыре\n\nтекст четыре";
        var html = renderer.Render("![[Заметка#Два]]", "s", Notes, reader: Articles(("zametka", body)));

        Assert.Contains("текст два", html);
        Assert.Contains("текст три", html);
        Assert.DoesNotContain("текст один", html);
        Assert.DoesNotContain("текст четыре", html);
    }

    [Fact]
    public void Block_embed_shows_only_that_block()
    {
        var html = renderer.Render("![[Заметка#^abc]]", "s", Notes,
                                   reader: Articles(("zametka", "первый\n\nвторой ^abc\n\nтретий")));

        Assert.Contains("второй", html);
        Assert.DoesNotContain("первый", html);
        Assert.DoesNotContain("третий", html);
    }

    [Fact]
    public void Embed_of_the_same_article_renders_the_section_again()
    {
        var html = renderer.Render("## Раздел\n\nтекст раздела\n\n![[#Раздел]]", "s", NoArticles.Instance,
                                   reader: Articles(("s", "## Раздел\n\nтекст раздела")));

        Assert.Equal(2, Regex.Matches(html, "текст раздела").Count);
    }

    [Fact]
    public void Links_and_images_inside_an_embed_point_to_the_source_article()
    {
        var html = renderer.Render("![[Заметка]]", "s", Notes,
                                   reader: Articles(("zametka", "[[#Раздел]] и ![[kartinka.png]]")));

        Assert.Contains("href=\"/zametka#раздел\"", html);
        Assert.Contains("src=\"/zametka/kartinka.png\"", html);
    }

    [Theory]
    [InlineData("![[Заметка]]", "## Раздел\n\n[к разделу](#Раздел)", "/zametka#%D1%80%D0%B0%D0%B7%D0%B4%D0%B5%D0%BB")]
    [InlineData("![[Заметка#Раздел]]", "## Раздел\n\n[к разделу](#Раздел)", "/zametka#%D1%80%D0%B0%D0%B7%D0%B4%D0%B5%D0%BB")]
    [InlineData("![[Заметка]]", "[к блоку](#^abc)", "/zametka#%5Eabc")]
    public void Markdown_link_with_an_anchor_inside_an_embed_points_to_the_source_article(
        string embed, string body, string href)
    {
        var html = renderer.Render(embed, "s", Notes, reader: Articles(("zametka", body)));

        Assert.Contains($"<a href=\"{href}\">", html);
    }

    [Fact]
    public void Embed_inside_an_embed_shows_the_text_of_the_innermost_note()
    {
        var html = renderer.Render("![[B]]", "a", new FakeArticles(("B", "b"), ("C", "c")),
                                   reader: Articles(("a", "![[B]]"), ("b", "текст B\n\n![[C]]"), ("c", "текст C")));

        Assert.Equal("<div class=\"embed\"><p>текст B</p><div class=\"embed\"><p>текст C</p></div></div>",
            Regex.Match(html, "(?s)<div class=\"embed\">.*</div>").Value.Replace("\n", ""));
    }

    [Fact]
    public void Tag_inside_a_link_text_stays_text_inside_an_embed()
    {
        var html = renderer.Render("![[Заметка]]", "s", Notes,
                                   reader: Articles(("zametka", "[#тег](https://example.com) и ![#тег](x.png)")));

        Assert.Contains("<a href=\"https://example.com\">#тег</a>", html);
        Assert.Contains("alt=\"#тег\"", html);
        Assert.DoesNotContain("class=\"tag\"", html);
    }

    [Fact]
    public void Headings_and_blocks_inside_an_embed_get_no_id()
    {
        var html = renderer.Render("![[Заметка]]\n\n![[Заметка#^abc]]", "s", Notes,
                                   reader: Articles(("zametka", "## Заголовок\n\nпервый ^abc")));

        Assert.Contains("<h2>Заголовок</h2>", html);
        Assert.DoesNotContain("id=\"^abc\"", html);
    }

    [Fact]
    public void Html_of_an_embed_is_cleaned()
    {
        var html = renderer.Render("![[Заметка]]", "s", Notes,
                                   reader: Articles(("zametka", "<script>alert(1)</script>текст")));

        Assert.DoesNotContain("<script", html);
        Assert.Contains("текст", html);
    }

    [Fact]
    public void Embed_that_embeds_itself_becomes_a_link()
    {
        var html = renderer.Render("![[Заметка]]", "s", Notes, reader: Articles(("zametka", "первый\n\n![[Заметка]]")));

        Assert.Contains("первый", html);
        Assert.Contains("<a href=\"/zametka\">Заметка</a>", html);
    }

    [Fact]
    public void Embed_in_the_middle_of_a_sentence_stays_a_link()
    {
        var html = renderer.Render("текст ![[Заметка]] хвост", "s", Notes, reader: Articles(("zametka", "вставка")));

        Assert.Contains("<a href=\"/zametka\">Заметка</a>", html);
        Assert.DoesNotContain("class=\"embed\"", html);
    }

    [Fact]
    public void Missing_section_stays_plain_text()
    {
        var html = renderer.Render("![[Заметка#Нет такого]]", "s", Notes, reader: Articles(("zametka", "текст")));

        Assert.DoesNotContain("class=\"embed\"", html);
        Assert.Contains("Заметка#Нет такого", html);
    }

    [Fact]
    public void Note_without_a_body_stays_plain_text()
    {
        var html = renderer.Render("![[Заметка]]", "s", Notes, reader: Articles());

        Assert.DoesNotContain("class=\"embed\"", html);
        Assert.Contains("Заметка", html);
    }

    [Fact]
    public void Without_a_reader_an_embed_stays_a_link()
        => Assert.Contains("<a href=\"/zametka\">Заметка</a>", renderer.Render("![[Заметка]]", "s", Notes));

    sealed class Reader(params (string Slug, string Body)[] articles) : IArticleReader
    {
        public string? Body(string slug) => articles.FirstOrDefault(article => article.Slug == slug).Body;
    }
}
