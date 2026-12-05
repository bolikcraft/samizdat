using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// Элементы статьи, у которых до этого был только браузерный вид: клавиши, линии, сноски, рамки.
public class ArticleStyleTests
{
    [Theory]
    [InlineData("main article kbd")]
    [InlineData("main article hr")]
    [InlineData("main article .footnotes")]
    [InlineData("main article iframe")]
    [InlineData("main article figure")]
    [InlineData("main article figcaption")]
    [InlineData("main article dl")]
    [InlineData("main article details:not(.callout)")]
    [InlineData("main article ins")]
    [InlineData("main article del")]
    public void Article_element_is_styled(string selector)
        => Assert.NotEqual("", StyleSheet.Rules(selector));

    [Fact]
    public void Iframe_never_gets_wider_than_the_article()
        => Assert.Matches(@"max-width:\s*100%", StyleSheet.Rules("main article iframe"));

    [Fact]
    public void Youtube_video_takes_the_column_with_a_16_9_box()
        => Assert.Matches(@"aspect-ratio:\s*16\s*/\s*9", StyleSheet.Rules("main article iframe[src*=\"youtube\"]"));

    [Fact]
    public void Footnotes_are_smaller_and_muted()
    {
        var declarations = StyleSheet.Rules("main article .footnotes");

        Assert.Matches(@"font-size:\s*0\.8\drem", declarations);
        Assert.Matches(@"color:\s*var\(--muted\)", declarations);
    }
}
