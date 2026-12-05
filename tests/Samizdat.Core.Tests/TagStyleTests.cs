using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// Тег — небольшая плашка цветом акцента.
public class TagStyleTests
{
    [Fact]
    public void Tag_is_a_small_pill_in_the_accent_color()
    {
        var declarations = StyleSheet.Rules(".tag");

        Assert.Matches(@"border-radius:\s*2em", declarations);
        Assert.Matches(@"font-size:\s*0\.8\drem", declarations);
        Assert.Matches(@"color:\s*var\(--accent\)", declarations);
        Assert.Matches(@"background:\s*color-mix\(in srgb,\s*var\(--accent\)\s*10%,\s*transparent\)", declarations);
    }
}
