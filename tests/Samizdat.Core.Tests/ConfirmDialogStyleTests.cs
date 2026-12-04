using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// Окно вопроса формы с data-confirm: договор из README о виде во встроенной теме.
public class ConfirmDialogStyleTests
{
    static string Style => new EmbeddedThemeSource().ReadText("assets/style.css")!;

    // Панель — то же стекло, что у блока «Поделиться»: тема меняет переменные, окно едет следом.
    [Fact]
    public void Dialog_is_a_glass_panel() =>
        Assert.Matches(@"dialog\.confirm\s*\{[^}]*background\s*:\s*var\(--panel\)", Style);

    [Fact]
    public void Page_behind_the_dialog_is_darkened() =>
        Assert.Matches(@"dialog\.confirm::backdrop\s*\{[^}]*background\s*:", Style);

    // Удаление необратимо: кнопка подтверждения цветом опасности, не акцентом.
    [Fact]
    public void Confirm_button_is_danger_coloured() =>
        Assert.Matches(@"\.confirm-ok\s*\{[^}]*color\s*:\s*var\(--danger\)", Style);

    // Браузер без backdrop-filter: без плотного запасного фона окно прозрачное.
    [Fact]
    public void Dialog_has_a_solid_fallback_background_without_blur() =>
        Assert.Matches(@"dialog\.confirm\s*\{[^}]*background\s*:\s*var\(--panel-solid\)", Style);

    [Fact]
    public void Page_does_not_scroll_behind_the_dialog() =>
        Assert.Matches(@"html:has\(dialog\.confirm\[open\]\)\s*\{[^}]*overflow\s*:\s*hidden", Style);
}
