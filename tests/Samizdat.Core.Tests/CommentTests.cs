using Markdig;
using Samizdat.Core.Rendering;

namespace Samizdat.Core.Tests;

/// Комментарии Obsidian не видны читателю и не попадают в индекс и обратные ссылки.
public class CommentTests
{
    readonly ArticleRenderer renderer = new();

    [Fact]
    public void Inline_comment_is_not_rendered()
    {
        var html = renderer.Render("видно %%скрыто%% и хвост", "s", NoArticles.Instance);

        Assert.Contains("видно", html);
        Assert.Contains("хвост", html);
        Assert.DoesNotContain("скрыто", html);
        Assert.DoesNotContain("%%", html);
    }

    [Fact]
    public void Block_comment_with_blank_lines_is_not_rendered()
    {
        var html = renderer.Render("до\n\n%%\nпервая\n\nвторая\n%%\n\nпосле", "s", NoArticles.Instance);

        Assert.Contains("до", html);
        Assert.Contains("после", html);
        Assert.DoesNotContain("первая", html);
        Assert.DoesNotContain("вторая", html);
        Assert.DoesNotContain("%%", html);
    }

    [Fact]
    public void Inline_comment_spans_a_line_break_inside_a_paragraph()
    {
        var html = renderer.Render("до %%скрыто\nтоже скрыто%% после", "s", NoArticles.Instance);

        Assert.Contains("после", html);
        Assert.DoesNotContain("скрыто", html);
    }

    [Fact]
    public void Empty_inline_comment_leaves_no_percent_signs()
    {
        Assert.DoesNotContain("%", renderer.Render("%%%%", "s", NoArticles.Instance));
        Assert.DoesNotContain("%", PlainText.Extract("%%%%"));
    }

    [Fact]
    public void Three_percent_signs_stay_text()
        => Assert.Contains("x %%% x", renderer.Render("x %%% x", "s", NoArticles.Instance));

    [Fact]
    public void Unclosed_percent_signs_stay_text()
        => Assert.Contains("100%%", renderer.Render("100%% и", "s", NoArticles.Instance));

    [Fact]
    public void Percent_signs_in_code_stay()
    {
        Assert.Contains("a %% b", renderer.Render("`a %% b`", "s", NoArticles.Instance));
        Assert.Contains("x %% y", renderer.Render("```\nx %% y\n```", "s", NoArticles.Instance));
    }

    [Fact]
    public void Text_after_the_closing_signs_is_dropped()
    {
        var html = renderer.Render("%%\nскрыто\n%% хвост", "s", NoArticles.Instance);

        Assert.DoesNotContain("скрыто", html);
        Assert.DoesNotContain("хвост", html);
    }

    [Fact]
    public void Index_does_not_get_the_comment()
    {
        var text = PlainText.Extract("до %%скрыто%% после\n\n%%\nтоже скрыто\n%%");

        Assert.Contains("после", text);
        Assert.DoesNotContain("скрыто", text);
        Assert.DoesNotContain("%%", text);
    }

    [Fact]
    public void Wiki_link_inside_a_comment_is_not_a_link_target()
    {
        var document = Markdig.Markdown.Parse("%%[[zametka]]%%\n\n%%\n[[drugaya]]\n%%", IndexPipeline.Instance);

        Assert.Empty(WikiLinks.Targets(document));
    }
}
