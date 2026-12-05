namespace Samizdat.Core.Tests;

/// Вид свёрнутого раздела: договор темы с app/assets/folding.js о классах `is-folded`
/// и `is-collapsed` и стрелке у заголовка.
public class FoldingStyleTests
{
    [Fact]
    public void Folded_elements_are_hidden()
    {
        var rules = StyleSheet.Rules("main article .is-folded");

        Assert.Contains("display: none", rules);
        Assert.Contains("!important", rules);
    }

    [Fact]
    public void Arrow_is_drawn_only_for_a_foldable_heading()
    {
        Assert.Contains("content:", StyleSheet.Rules("main article h2[tabindex]::before"));
        Assert.DoesNotContain("content:", StyleSheet.Rules("main article h2::before"));
    }

    [Fact]
    public void Collapsed_arrow_points_sideways() =>
        Assert.Contains("transform: rotate(-90deg)", StyleSheet.Rules("main article .is-collapsed[tabindex]::before"));
}
