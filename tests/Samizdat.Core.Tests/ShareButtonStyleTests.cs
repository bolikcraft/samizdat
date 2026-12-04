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

    // Ширина колонки сетки не зависит от самого широкого содержимого: иначе на узком окне
    // панель с живой ссылкой шире себя и получает горизонтальную полосу.
    [Fact]
    public void Live_link_grid_stays_within_the_panel() =>
        Assert.Matches(@"\.share-live\s*\{[^}]*grid-template-columns\s*:\s*minmax\(0,\s*1fr\)", Style);

    // Запасной фон стоит раньше основного правила панели и весит столько же: без более сильного
    // селектора (.shell) в браузере без backdrop-filter панель остаётся прозрачной.
    [Fact]
    public void Panel_has_a_solid_fallback_background_without_blur() =>
        Assert.Matches(@"\.shell main\s*>\s*\.share\s*>\s*:not\(summary\)\s*\{[^}]*background\s*:\s*var\(--panel-solid\)", Style);
}
