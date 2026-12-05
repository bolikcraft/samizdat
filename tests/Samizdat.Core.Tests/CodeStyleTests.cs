using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// Цвета кода — роли Obsidian. В светлой схеме шесть цветов затемнены до контраста 4.5:1.
public class CodeStyleTests
{
    public static readonly TheoryData<string, string, string> TokenColors = new()
    {
        { "--code-pink", "#c8367c", "#fa99cd" },
        { "--code-green", "#068237", "#44cf6e" },
        { "--code-purple", "#7852ee", "#a882ff" },
        { "--code-yellow", "#8b6b00", "#e0de71" },
        { "--code-cyan", "#007c7a", "#53dfdd" },
        { "--code-red", "#d42d41", "#fb464c" },
        { "--code-orange", "#b15800", "#e9973f" },
    };

    static double Contrast(string first, string second)
    {
        static double Luminance(string hex)
        {
            var channels = new[] { 1, 3, 5 }
                .Select(at => Convert.ToInt32(hex.Substring(at, 2), 16) / 255.0)
                .Select(value => value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4))
                .ToArray();
            return 0.2126 * channels[0] + 0.7152 * channels[1] + 0.0722 * channels[2];
        }

        var high = Math.Max(Luminance(first), Luminance(second));
        var low = Math.Min(Luminance(first), Luminance(second));
        return (high + 0.05) / (low + 0.05);
    }

    [Theory]
    [MemberData(nameof(TokenColors))]
    public void Token_color_is_defined_in_both_schemes(string variable, string light, string dark)
    {
        Assert.Equal(light, StyleSheet.Value(StyleSheet.Rules(":root"), variable));
        Assert.Equal(dark, StyleSheet.Value(StyleSheet.Rules(":root[data-color-scheme=\"dark\"]"), variable));
        Assert.Equal(dark, StyleSheet.Value(StyleSheet.Rules(":root:not([data-color-scheme=\"light\"])"), variable));
    }

    [Theory]
    [MemberData(nameof(TokenColors))]
    public void Token_color_keeps_contrast_4_5_on_the_code_background(string variable, string light, string dark)
    {
        Assert.True(Contrast(light, "#f5f5f3") >= 4.5, $"{variable}: {light} on the light code background");
        Assert.True(Contrast(dark, "#232323") >= 4.5, $"{variable}: {dark} on the dark code background");
    }

    [Fact]
    public void Highlight_classes_take_the_token_colors()
    {
        Assert.Matches(@"color:\s*var\(--code-pink\)", StyleSheet.Rules(".hljs-keyword"));
        Assert.Matches(@"color:\s*var\(--code-green\)", StyleSheet.Rules(".hljs-string"));
        Assert.Matches(@"color:\s*var\(--code-purple\)", StyleSheet.Rules(".hljs-number"));
        Assert.Matches(@"color:\s*var\(--code-yellow\)", StyleSheet.Rules(".hljs-title.function_"));
        Assert.Matches(@"color:\s*var\(--muted\)", StyleSheet.Rules(".hljs-comment"));
        Assert.Matches(@"color:\s*var\(--code-red\)", StyleSheet.Rules(".hljs-tag"));
    }

    [Fact]
    public void Rule_for_the_server_side_highlighter_is_gone()
        => Assert.Equal("", StyleSheet.Rules("div[style] > pre"));

    [Fact]
    public void Code_caption_is_smaller_and_muted()
    {
        var declarations = StyleSheet.Rules(".code-title");

        Assert.Matches(@"font-size:\s*0\.8\d?rem", declarations);
        Assert.Matches(@"color:\s*var\(--muted\)", declarations);
    }

    [Fact]
    public void Formula_is_slightly_larger_than_the_text()
        => Assert.Matches(@"font-size:\s*1\.1em", StyleSheet.Rules(".katex"));
}
