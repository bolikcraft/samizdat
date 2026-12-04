using Samizdat.Core.Themes;

namespace Samizdat.Core.Tests;

/// Меню действий статьи в шапке: договор из README о виде во встроенной теме.
public class ArticleMenuStyleTests
{
    static string Style => new EmbeddedThemeSource().ReadText("assets/style.css")!;

    // Одни правила с меню пользователя: вид списка тот же, копий правил нет.
    [Fact]
    public void Menu_shares_the_rules_of_the_user_menu() =>
        Assert.Matches(@"\.user-menu,\s*\.article-menu\s*\{[^}]*position\s*:\s*relative", Style);

    // Браузер скрывает hidden стилями по умолчанию, а авторский display их сильнее: без статьи
    // на странице осталась бы кнопка с пустым меню.
    [Fact]
    public void Hidden_attribute_still_hides_the_menu() =>
        Assert.DoesNotMatch(@"(?<![\w.-])\.article-menu\s*\{[^}]*display\s*:", Style);

    // Селектор привязан к summary: правило .menu-label без предков спрятало бы такой же <span>
    // в тексте статьи.
    [Fact]
    public void Button_name_is_hidden_from_the_eyes() =>
        Assert.Matches(@"summary\s+\.menu-label\s*\{[^}]*clip-path\s*:\s*inset\(50%\)", Style);

    // Свободное место шапки делится по обе стороны поиска: кнопка «⋯» и меню пользователя
    // прижимаются к правому краю и стоят вплотную.
    [Fact]
    public void Button_stands_next_to_the_user_menu_at_the_right_edge() =>
        Assert.Matches(@"\.top \.search\s*\{[^}]*margin\s*:\s*0 auto", Style);

    // На узком экране кнопка «⋯» отнимала место у названия сайта: оно сжималось до одной буквы.
    // Правило лежит внутри медиазапроса и действует только на шапке с меню.
    [Fact]
    public void Narrow_screen_keeps_room_for_the_site_title_next_to_the_menu() =>
        Assert.Matches(
            @"@media \(max-width: 720px\)(?:(?!@media)[\s\S])*?" +
            @"\.top:has\(\.article-menu\) \.top-home\s*\{[^}]*min-width\s*:",
            Style);

    // Браузер без backdrop-filter: список меню остаётся плотным, а не прозрачным.
    [Fact]
    public void Menu_has_a_solid_fallback_background_without_blur() =>
        Assert.Matches(@"\.article-menu ul\s*\{[^}]*background\s*:\s*var\(--panel-solid\)", Style);
}
