using Samizdat.Core.Rendering;

namespace Samizdat.Core.Tests;

/// Разметка текста как в Obsidian: одиночный перевод строки — новая строка, шорткод — эмодзи.
public class TextSyntaxTests
{
    readonly ArticleRenderer renderer = new();

    [Fact]
    public void Single_newline_inside_a_paragraph_is_a_line_break()
        => Assert.Contains("первая<br>\nвторая", renderer.Render("первая\nвторая", "s", NoArticles.Instance));

    [Fact]
    public void Blank_line_still_splits_paragraphs()
        => Assert.Contains("</p>\n<p>", renderer.Render("первая\n\nвторая", "s", NoArticles.Instance));

    [Fact]
    public void Emoji_shortcode_becomes_an_emoji()
        => Assert.Contains("😄", renderer.Render("улыбка :smile:", "s", NoArticles.Instance));

    [Fact]
    public void Smiley_stays_text()
        => Assert.Contains(":)", renderer.Render("привет :)", "s", NoArticles.Instance));

    [Fact]
    public void Index_gets_the_emoji_and_the_line_break()
    {
        var text = PlainText.Extract(":smile:\nвторая");

        Assert.Contains("😄", text);
        Assert.Contains("\n", text);
    }
}
