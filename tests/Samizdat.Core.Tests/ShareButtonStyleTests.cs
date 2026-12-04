using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// Кнопка «Поделиться»: договор из README о виде блока во встроенной теме.
public class ShareButtonStyleTests
{
    static string Style => new EmbeddedThemeSource().ReadText("assets/style.css")!;

    // Только прямой ребёнок <main>: чистка оставляет в тексте статьи class, и заметка со своим
    // <div class="share"> не должна улетать в угол.
    [Fact]
    public void Share_block_is_fixed_to_the_window_corner() =>
        Assert.Matches(@"main\s*>\s*\.share\s*\{[^}]*position\s*:\s*fixed", Style);

    // Селектор привязан к summary: правило .share-label без предков спрятало бы такой же <span>
    // в тексте статьи.
    [Fact]
    public void Button_name_is_hidden_from_the_eyes() =>
        Assert.Matches(@"summary\s+\.share-label\s*\{[^}]*clip-path\s*:\s*inset\(50%\)", Style);

    [Fact]
    public void Article_keeps_room_above_the_button_at_the_end_of_the_scroll() =>
        Assert.Matches(@"main:has\(>\s*\.share\)\s*\{[^}]*padding-bottom", Style);
}
