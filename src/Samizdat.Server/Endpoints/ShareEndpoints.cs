using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Samizdat.Core;
using Samizdat.Core.Localization;
using Samizdat.Core.Rendering;
using Samizdat.Core.Themes;
using Samizdat.Server.Auth;
using Samizdat.Server.Data;
using Samizdat.Server.Rendering;
using Samizdat.Server.Storage;

namespace Samizdat.Server.Endpoints;

public static class ShareEndpoints
{
    public static void MapShare(this WebApplication app)
    {
        app.MapGet("/s/{token}", (string token, SamizdatDbContext db, ArticleFiles files,
                                  PageRenderer pages, ArticleRenderer markdown, PageCache cache,
                                  IThemeSource theme, SiteSettings settings, HttpContext context,
                                  Translator text) =>
        {
            // Ставим до любого ответа: после отзыва ссылки страница не должна лежать в браузере или прокси.
            context.Response.Headers.CacheControl = "no-store";

            var link = db.ShareLinks.FirstOrDefault(row => row.Token == token);
            if (link is null) return GuestPages.NotFound(pages, settings, text);
            if (!link.IsAlive(DateTimeOffset.UtcNow)) return GuestPages.Gone(pages, settings, text);

            var row = db.Articles.Find(link.Slug);
            if (row is null || !files.MarkdownExists(link.Slug)) return GuestPages.NotFound(pages, settings, text);

            // Видимость ссылке не указ: она про пользователей сайта, а ссылка — про постороннего,
            // и живёт своим сроком. Передумал — отзови её кнопкой.

            // Отдельный ключ кэша: у гостя другой html, без дерева и меню. Catalog пуст — на гостевой
            // странице нет списка статей. View нужен здесь так же, как на странице владельца:
            // см. SiteSettings.ViewFingerprint.
            // Разделитель "/" в slug запрещён, поэтому ключ гостя не может совпасть с ключом статьи.
            // Язык — в имени ячейки, не в PageKey: как и на странице владельца (см. PageEndpoints),
            // иначе первый гость с личным языком застревает в кэше для всех остальных.
            var key = new PageKey(Content: row.ContentHash, Theme: theme.Version,
                                  Catalog: "", View: settings.ViewFingerprint);
            var html = cache.GetOrBuild($"share/{text.Code}/{link.Slug}", key, () =>
            {
                var text = files.ReadMarkdown(link.Slug)!;
                var parsed = FrontMatterParser.Parse(text);
                // Заголовок и описание идут в <title> и <h1> как есть.
                parsed.FrontMatter.RemoveControlCharacters();
                var asZip = files.Attachments(link.Slug).Any();

                return pages.Render("article.html", new()
                {
                    ["page_title"] = parsed.FrontMatter.Title ?? link.Slug,
                    ["description"] = parsed.FrontMatter.Description,
                    ["site"] = PageEndpoints.SiteModel(settings),
                    ["noindex"] = true,
                    ["article"] = new Dictionary<string, object?>
                    {
                        ["slug"] = link.Slug,
                        ["title"] = parsed.FrontMatter.Title ?? link.Slug,
                        ["description"] = parsed.FrontMatter.Description,
                        ["date"] = parsed.FrontMatter.Date?.ToString("yyyy-MM-dd"),
                        // NoArticles: любая вики-ссылка станет текстом, чужие slug не утекают.
                        ["html"] = markdown.Render(parsed.Body, link.Slug, NoArticles.Instance, AttachmentBase,
                                                   diagrams: settings.Diagrams,
                                                   title: parsed.FrontMatter.Title ?? link.Slug),
                        ["download_url"] = ArticleAccess.CanDownloadByShare(settings.Download)
                            ? DownloadUrl
                            : null,
                        ["download_label"] = asZip ? ".zip" : ".md",
                    },
                    // Гостю делиться нечем: ссылка у него уже есть, панель на его странице пуста.
                    ["share_panel"] = "",
                    // nav и user пусты: тема не рисует ни боковика, ни меню владельца.
                });
            });

            // Одним запросом к базе, а не чтением и записью: параллельные открытия не теряют счёт.
            var now = DateTimeOffset.UtcNow;
            db.ShareLinks.Where(row => row.Id == link.Id)
                .ExecuteUpdate(set => set
                    .SetProperty(row => row.OpenedCount, row => row.OpenedCount + 1)
                    .SetProperty(row => row.LastOpenedAt, now));

            return Results.Content(html.Replace(AttachmentBase, $"/s/{token}/")
                                       .Replace(DownloadUrl, $"/download/s/{token}"),
                                   "text/html; charset=utf-8");
        }).AllowAnonymous();

        // Счётчик открытий тут не трогаем: статья с тремя картинками дала бы четыре открытия.
        app.MapGet("/s/{token}/{file}", (string token, string file, SamizdatDbContext db, ArticleFiles files,
                                        HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";

            var link = db.ShareLinks.FirstOrDefault(row => row.Token == token);
            if (link is null || !link.IsAlive(DateTimeOffset.UtcNow)) return Results.NotFound();

            // Slug берётся из ссылки, а не из запроса: по чужому файлу этот токен не пройдёт.
            var path = files.AttachmentPath(link.Slug, file);
            if (path is null) return Results.NotFound();

            return AttachmentFile.Serve(context, path);
        }).AllowAnonymous();

        app.MapPost("/share", async (HttpContext context, SamizdatDbContext db, ClaimsPrincipal user) =>
        {
            var form = await context.Request.ReadFormAsync();
            var slug = form["slug"].ToString();
            var note = form["note"].ToString().Trim();

            if (!int.TryParse(form["days"], out var days) || !AllowedDays.Contains(days))
                return Results.BadRequest();
            if (note.Length > 200) return Results.BadRequest();
            // Пустой slug — испорченная форма, а не «статьи нет»: спека обещает тут 400.
            if (slug.Length == 0) return Results.BadRequest();

            var article = await db.Articles.FindAsync(slug);
            if (article is null) return Results.NotFound();
            var role = ArticleAccess.RoleOf(user);
            // Именно StatusCode, а не Results.Forbid(): Forbid отдаёт cookie-схеме редирект
            // на страницу «доступа нет», а нам нужен честный код ответа.
            if (!ArticleAccess.CanShare(article.Visibility, role))
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            if (SettingsPage.CurrentUser(db, user) is not { } me)
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            var now = DateTimeOffset.UtcNow;
            var expires = days == 0 ? null : (DateTimeOffset?)now.AddDays(days);

            // Проверка «живая уже есть» и вставка — под блокировкой: без неё двойное нажатие
            // даёт два живых адреса.
            await using var transaction = await db.Database.BeginTransactionAsync();
            await LockSlug(db, slug);

            // Живая ссылка у статьи одна: второе нажатие меняет ей срок, а не плодит адрес.
            // Мёртвую не оживляем — отозванный или истёкший адрес остаётся мёртвым навсегда.
            var live = await LiveLinks(db, slug, now).FirstOrDefaultAsync();
            if (live is not null)
            {
                if (!ArticleAccess.CanManageShare(role, live.CreatedByUserId, me.Id))
                {
                    await transaction.RollbackAsync();
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                live.ExpiresAt = expires;
                if (note.Length > 0) live.Note = note;
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                return BackToArticle(slug);
            }

            db.ShareLinks.Add(new ShareLinkRow
            {
                Token = ShareToken.Create(),
                Slug = slug,
                Note = note.Length == 0 ? null : note,
                CreatedAt = now,
                ExpiresAt = expires,
                CreatedByUserId = me.Id,
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();

            // Ссылка видна прямо на статье, в блоке «Поделиться» — возвращаемся туда.
            return BackToArticle(slug);
        }).RequireAuthorization().RequireValidToken();

        app.MapPost("/share/revoke", async (HttpContext context, SamizdatDbContext db, ClaimsPrincipal user) =>
        {
            var form = await context.Request.ReadFormAsync();
            var slug = form["slug"].ToString();
            if (slug.Length == 0) return Results.BadRequest();

            var article = await db.Articles.FindAsync(slug);
            if (article is null) return Results.NotFound();
            var role = ArticleAccess.RoleOf(user);
            if (!ArticleAccess.CanShare(article.Visibility, role))
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            if (SettingsPage.CurrentUser(db, user) is not { } me)
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            var now = DateTimeOffset.UtcNow;
            // Под той же блокировкой, что создание: иначе параллельный /share добавит ссылку
            // между выборкой и отзывом, и она останется живой.
            await using var transaction = await db.Database.BeginTransactionAsync();
            await LockSlug(db, slug);

            var live = await LiveLinks(db, slug, now)
                .Select(link => new { link.Id, link.CreatedByUserId })
                .ToListAsync();
            var allowed = live
                .Where(link => ArticleAccess.CanManageShare(role, link.CreatedByUserId, me.Id))
                .Select(link => link.Id)
                .ToList();
            if (live.Count > 0 && allowed.Count == 0)
            {
                await transaction.RollbackAsync();
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            // Все живые разом: дубли, оставшиеся от гонки до блокировки, гаснут вместе.
            await db.ShareLinks
                .Where(link => allowed.Contains(link.Id))
                .ExecuteUpdateAsync(set => set.SetProperty(link => link.RevokedAt, (DateTimeOffset?)now));
            await transaction.CommitAsync();

            return BackToArticle(slug);
        }).RequireAuthorization().RequireValidToken();

        // Действие над статьёй, а не над её адресом: slug приходит полем формы — тем же приёмом,
        // что у /share. Сегмент visibility зарезервирован, статьи с таким slug не бывает.
        app.MapPost("/visibility", async (HttpContext context, SamizdatDbContext db, ClaimsPrincipal user) =>
        {
            // Именно StatusCode, а не Results.Forbid(): Forbid отдаёт cookie-схеме редирект
            // на страницу «доступа нет», а нам нужен честный код ответа.
            if (!ArticleAccess.CanSwitchVisibility(ArticleAccess.RoleOf(user)))
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            var form = await context.Request.ReadFormAsync();
            var slug = form["slug"].ToString();
            if (slug.Length == 0) return Results.BadRequest("Нет статьи");

            var row = db.Articles.Find(slug);
            if (row is null) return Results.NotFound();

            row.Visibility = form["visibility"].ToString() == "shared"
                ? ArticleVisibility.Shared
                : ArticleVisibility.Private;
            row.VisibilityChangedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();

            return BackToArticle(slug);
        }).RequireValidToken();

        // Удаление из меню статьи в шапке: slug приходит полем формы, как у /visibility.
        // Сегмент delete зарезервирован. Статьи больше нет — ведём на главную.
        app.MapPost("/delete", async (HttpContext context, SamizdatDbContext db, ClaimsPrincipal user,
                                      ArticleFiles files, ILogger<Program> logger) =>
        {
            if (!ArticleAccess.CanDelete(ArticleAccess.RoleOf(user)))
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            var form = await context.Request.ReadFormAsync();
            var slug = form["slug"].ToString();
            if (slug.Length == 0) return Results.BadRequest("Нет статьи");
            if (!await ApiEndpoints.RemoveArticleAsync(db, files, slug, logger))
                return Results.BadRequest("Плохой slug");

            return Results.Redirect("/");
        }).RequireValidToken();
    }

    // Kestrel не пишет не-ASCII в заголовок Location и отвечает 500: slug кодируем сами. Здесь,
    // в отличие от AsciiRedirect (см. AuthEndpoints), значение — не готовый путь, а сам slug:
    // Uri.EscapeDataString заодно экранирует ?, # и % (SafeName их и так не пускает при выкладке,
    // но чужой slug мог лечь до этого запрета).
    static IResult BackToArticle(string slug) => Results.Redirect($"/{Uri.EscapeDataString(slug)}");

    // День, неделя, месяц, год и «без срока»: другие значения формой не выдаются и не принимаются.
    static readonly int[] AllowedDays = [0, 1, 7, 30, 365];

    // Base вложений в кэшированном html — плейсхолдер: html один на статью, а токен у каждой ссылки свой.
    internal static readonly string AttachmentBase = PagePlaceholder.Of("SHARE_BASE") + "/";

    // Адрес скачивания в кэшированном html — тоже плейсхолдер: html один на статью, а токен
    // у каждой ссылки свой.
    internal static readonly string DownloadUrl = PagePlaceholder.Of("SHARE_DOWNLOAD");

    // Своё пространство ключей: ApiEndpoints держит slug на время PUT/DELETE статьи,
    // и «Поделиться» не должно ждать выкладку.
    const int ShareLockNamespace = 587_240_120;

    static Task LockSlug(SamizdatDbContext db, string slug)
        => db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ShareLockNamespace}, hashtext({slug}))");

    /// Живые ссылки статьи, новые первыми. Условие повторяет ShareLinkRow.IsAlive: сам метод
    /// в SQL не переводится. Порядок нужен, чтобы панель и форма брали одну и ту же ссылку.
    internal static IQueryable<ShareLinkRow> LiveLinks(SamizdatDbContext db, string slug, DateTimeOffset now)
        => db.ShareLinks
            .Where(link => link.Slug == slug && link.RevokedAt == null
                           && (link.ExpiresAt == null || link.ExpiresAt > now))
            .OrderByDescending(link => link.CreatedAt)
            .ThenByDescending(link => link.Id);
}
