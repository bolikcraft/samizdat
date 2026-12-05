using Samizdat.Core.Rendering;

namespace Samizdat.Core.Tests;

public class EmbedTests
{
    readonly ArticleRenderer renderer = new();

    [Fact]
    public void Image_embed_points_to_article_folder()
    {
        var html = renderer.Render("![[схема.png]]", "proxmox", NoArticles.Instance);

        Assert.Contains("<img src=\"/proxmox/", html);
        Assert.Contains(".png\"", html);
    }

    [Fact]
    public void Name_with_spaces_is_url_encoded()
    {
        var html = renderer.Render("![[моя схема.png]]", "s", NoArticles.Instance);

        Assert.Contains("%20", html);
        Assert.DoesNotContain("моя схема.png\"", html);
    }

    [Fact]
    public void Note_embed_without_extension_renders_as_link_text()
    {
        var html = renderer.Render("![[Другая заметка]]", "s", NoArticles.Instance);

        Assert.DoesNotContain("<img", html);
    }

    [Fact]
    public void Normal_markdown_image_still_works()
    {
        var html = renderer.Render("![подпись](/s/pic.png)", "s", NoArticles.Instance);

        Assert.Contains("<img src=\"/s/pic.png\"", html);
    }

    [Fact]
    public void Path_traversal_in_target_is_stripped_to_file_name()
    {
        var html = renderer.Render("![[../../secret.png]]", "s", NoArticles.Instance);

        Assert.Contains("<img src=\"/s/secret.png\"", html);
        Assert.DoesNotContain("..", html);
    }

    [Fact]
    public void Embed_uses_given_attachment_base()
    {
        var html = renderer.Render("![[shema.png]]", "statya", NoArticles.Instance,
                                   attachmentBase: "/s/abc/");

        Assert.Contains("""<img src="/s/abc/shema.png" alt="shema">""", html);
    }

    [Fact]
    public void Embed_without_attachment_base_points_to_article_folder()
    {
        var html = renderer.Render("![[shema.png]]", "statya", NoArticles.Instance);

        Assert.Contains("""<img src="/statya/shema.png" alt="shema">""", html);
    }

    [Fact]
    public void Relative_markdown_image_points_to_article_folder()
    {
        var html = renderer.Render("![Ёжик](ezh.png)", "statya", NoArticles.Instance);

        Assert.Contains("src=\"/statya/ezh.png\"", html);
    }

    [Fact]
    public void Relative_markdown_image_uses_given_attachment_base()
    {
        var html = renderer.Render("![Ёжик](ezh.png)", "statya", NoArticles.Instance,
                                   attachmentBase: "/s/abc/");

        Assert.Contains("src=\"/s/abc/ezh.png\"", html);
    }

    [Fact]
    public void External_markdown_image_stays_as_is()
    {
        var html = renderer.Render("![x](https://example.com/x.png)", "statya", NoArticles.Instance);

        Assert.Contains("src=\"https://example.com/x.png\"", html);
    }

    [Fact]
    public void Absolute_markdown_image_stays_as_is()
    {
        var html = renderer.Render("![x](/x.png)", "statya", NoArticles.Instance);

        Assert.Contains("src=\"/x.png\"", html);
    }

    [Fact]
    public void Relative_markdown_link_is_not_touched()
    {
        var html = renderer.Render("[текст](drugaya)", "statya", NoArticles.Instance);

        Assert.Contains("href=\"drugaya\"", html);
    }

    [Fact]
    public void Embed_size_becomes_width()
    {
        var html = renderer.Render("![[shema.png|300]]", "statya", NoArticles.Instance);

        Assert.Contains("""<img src="/statya/shema.png" alt="shema" width="300">""", html);
    }

    [Fact]
    public void Embed_width_and_height_become_attributes()
    {
        var html = renderer.Render("![[shema.png|300x200]]", "statya", NoArticles.Instance);

        Assert.Contains("""<img src="/statya/shema.png" alt="shema" width="300" height="200">""", html);
    }

    [Fact]
    public void Embed_caption_before_size_stays_alt()
    {
        var html = renderer.Render("![[shema.png|Схема сети|300]]", "statya", NoArticles.Instance);

        Assert.Contains("""<img src="/statya/shema.png" alt="Схема сети" width="300">""", html);
    }

    [Fact]
    public void Embed_caption_without_size_stays_alt()
    {
        var html = renderer.Render("![[shema.png|Схема сети]]", "statya", NoArticles.Instance);

        Assert.Contains("""<img src="/statya/shema.png" alt="Схема сети">""", html);
    }

    [Fact]
    public void Embed_anchor_is_dropped_from_the_file_name()
    {
        var html = renderer.Render("![[shema.png#part]]", "statya", NoArticles.Instance);

        Assert.Contains("""<img src="/statya/shema.png" alt="shema">""", html);
    }

    [Fact]
    public void Escaped_pipe_in_a_table_cell_stays_a_size()
    {
        var html = renderer.Render("| Картинка |\n| - |\n| ![[shema.png\\|32]] |", "statya", NoArticles.Instance);

        Assert.Contains("<img src=\"/statya/shema.png\" alt=\"shema\" width=\"32\">", html);
    }
    [Fact]
    public void Markdown_image_size_becomes_width()
    {
        var html = renderer.Render("![схема|128](shema.png)", "statya", NoArticles.Instance);

        Assert.Contains("src=\"/statya/shema.png\"", html);
        Assert.Contains("alt=\"схема\"", html);
        Assert.Contains("width=\"128\"", html);
        Assert.DoesNotContain("|128", html);
    }

    [Fact]
    public void Markdown_image_width_and_height_become_attributes()
    {
        var html = renderer.Render("![схема|100x200](shema.png)", "statya", NoArticles.Instance);

        Assert.Contains("width=\"100\"", html);
        Assert.Contains("height=\"200\"", html);
        Assert.Contains("alt=\"схема\"", html);
    }

    [Fact]
    public void Markdown_image_without_a_caption_gets_the_file_name_as_alt()
        => Assert.Contains("alt=\"shema\"", renderer.Render("![|100](shema.png)", "statya", NoArticles.Instance));

    [Fact]
    public void External_markdown_image_gets_its_size_and_keeps_its_address()
    {
        var html = renderer.Render("![схема|128](https://example.com/x.png)", "statya", NoArticles.Instance);

        Assert.Contains("src=\"https://example.com/x.png\"", html);
        Assert.Contains("width=\"128\"", html);
        Assert.Contains("alt=\"схема\"", html);
    }
    [Theory]
    [InlineData("0")]
    [InlineData("300x0")]
    public void Embed_zero_size_is_not_a_size(string label)
    {
        var html = renderer.Render($"![[shema.png|{label}]]", "statya", NoArticles.Instance);

        Assert.Contains($"""<img src="/statya/shema.png" alt="{label}">""", html);
    }
}
