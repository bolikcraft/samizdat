using System.Collections.Concurrent;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;
using Samizdat.Core;
using Samizdat.Core.Localization;
using Samizdat.Core.Navigation;
using Samizdat.Core.Rendering;
using Samizdat.Core.Themes;
using Samizdat.Server.Auth;
using Samizdat.Server.Data;
using Samizdat.Server.Rendering;
using Samizdat.Server.Search;
using Samizdat.Server.Storage;

namespace Samizdat.Server.Endpoints;

public static class PageEndpoints
{
    static readonly FileExtensionContentTypeProvider ContentTypes = new();

    // ETag файлов ядра по пути. Файлы лежат в сборке и до перезапуска не меняются, поэтому хэш
    // считается один раз. Ключ — только путь найденного файла: чужой адрес словарь не растит.
    static readonly ConcurrentDictionary<string, EntityTagHeaderValue> AppTags = new();

    // Логин в кэшированной странице: ячейка общая для всех читателей и для всех владельцев.
    static readonly string LoginPlaceholder = PagePlaceholder.Of("USER_LOGIN");

    public static RouteGroupBuilder MapPages(this WebApplication app)
    {
        var group = app.MapGroup("");

        group.MapGet("/", (PageRenderer pages, SamizdatDbContext db, SiteSettings settings, ClaimsPrincipal user,
                           IAntiforgery antiforgery, HttpContext context) =>
        {
            var isOwner = ArticleAccess.IsOwner(user);
            var rows = db.Articles.OrderByDescending(article => article.Date).ToList();
            var list = rows.Select(article => new Dictionary<string, object?>
            {
                ["slug"] = article.Slug,
                ["title"] = article.Title,
                // Описание — часть текста статьи: у закрытой читатель видит только заголовок.
                ["description"] = isOwner || article.Visibility == ArticleVisibility.Shared
                    ? article.Description
                    : null,
                ["date"] = article.Date.HasValue ? article.Date.Value.ToString("yyyy-MM-dd") : null,
                ["is_shared"] = article.Visibility == ArticleVisibility.Shared,
                ["as_link"] = isOwner || article.Visibility == ArticleVisibility.Shared,
            }).ToList();

            return Results.Content(pages.Render("index.html", new()
            {
                ["page_title"] = settings.TitleOrDefault,
                ["site"] = SiteModel(settings),
                ["articles"] = list,
                ["nav"] = Navigation(db, currentSlug: null, isOwner),
                ["user"] = UserModel(user),
                ["antiforgery"] = AntiforgeryHtml.Field(antiforgery, context),
            }), "text/html; charset=utf-8");
        });

        group.MapGet("/search", async (string? q, PageRenderer pages, ArticleSearch search, SamizdatDbContext db,
                                       SiteSettings settings, ClaimsPrincipal user, IAntiforgery antiforgery,
                                       HttpContext context, Translator text) =>
        {
            var query = (q ?? "").Trim();
            var isOwner = ArticleAccess.IsOwner(user);

            IReadOnlyList<SearchHit> hits = query.Length == 0 ? [] : await search.Find(query, isOwner);
            // Похожие показываем только вместо пустого ответа: точные находки они бы разбавили шумом.
            var guess = query.Length > 0 && hits.Count == 0;
            if (guess) hits = await search.FindSimilar(query, isOwner);

            return Results.Content(pages.Render("search.html", new()
            {
                ["page_title"] = query.Length == 0
                    ? text["search.title"]
                    : text.Format("title.search_for", query),
                ["site"] = SiteModel(settings),
                ["nav"] = Navigation(db, currentSlug: null, isOwner),
                ["user"] = UserModel(user),
                ["antiforgery"] = AntiforgeryHtml.Field(antiforgery, context),
                ["search_query"] = query,
                ["is_guess"] = guess && hits.Count > 0,
                ["capped"] = hits.Count == ArticleSearch.Limit,
                ["hits"] = hits.Select(hit => new Dictionary<string, object?>
                {
                    ["slug"] = hit.Slug,
                    ["title"] = hit.Title,
                    ["folder"] = hit.Folder,
                    ["as_link"] = hit.CanOpen,
                    // Готовый html: экранирование и подсветка уже сделаны, в шаблоне идёт сырым.
                    ["snippet"] = hit.Snippet is null ? null : SearchSnippet.ToHtml(hit.Snippet),
                }).ToList(),
            }), "text/html; charset=utf-8");
        }).RequireRateLimiting(SearchLimits.Policy);

        group.MapGet("/{slug}", (string slug, PageRenderer pages, ArticleFiles files,
                                 ArticleRenderer markdown,
                                 PageCache cache, IThemeSource theme, SamizdatDbContext db,
                                 SiteSettings settings, ClaimsPrincipal user, ILogger<Program> logger,
                                 IAntiforgery antiforgery, HttpContext context, Translator text) =>
        {
            var row = db.Articles.Find(slug);
            if (row is null)
            {
                if (files.ReadMarkdown(slug) is not null)
                    logger.LogWarning("Статья {Slug} есть на диске, но её нет в базе", slug);
                return NotFound(pages, db, settings, user, antiforgery, context, text);
            }

            if (!files.MarkdownExists(slug)) return NotFound(pages, db, settings, user, antiforgery, context, text);

            if (!ArticleAccess.CanRead(row.Visibility, ArticleAccess.RoleOf(user)))
                return Forbidden(pages, db, settings, user, antiforgery, context, text);

            // Content — content_hash из БД, а не отпечаток файла: PUT меняет хэш всегда, даже если
            // mtime и длина файла на диске совпали со старой версией. Catalog сбрасывает кэш, когда
            // меняется список статей: иначе дерево на старой странице этого не заметит.
            var key = new PageKey(Content: row.ContentHash, Theme: theme.Version,
                                  Catalog: CatalogFingerprint.Of(db), View: settings.ViewFingerprint);
            var isOwner = ArticleAccess.IsOwner(user);
            // Строим здесь, не через DI: видимость статьи решает, какие вики-ссылки резолвятся,
            // а isOwner — параметр обработчика, из контейнера его не достать.
            var articles = new DbArticleLookup(db, isOwner);
            // Своя ячейка, а не роль и язык в ключе: с общей ячейкой владелец и читатель, как и
            // двое с разными языками, вытесняли бы страницы друг друга, и каждый второй запрос
            // шёл бы в полный рендер.
            var cell = $"{text.Code}/{(isOwner ? slug : $"reader/{slug}")}";
            var html = cache.GetOrBuild(cell, key, () =>
            {
                var text = files.ReadMarkdown(slug)!;
                var parsed = FrontMatterParser.Parse(text);
                // Заголовок и описание идут в <title> и <h1> как есть.
                parsed.FrontMatter.RemoveControlCharacters();
                var body = markdown.Render(parsed.Body, slug, articles, diagrams: settings.Diagrams,
                                           reader: new ArticleReader(files), title: parsed.FrontMatter.Title ?? slug);

                // Формат считается тут же, внутри сборки страницы: ключ кэша — ContentHash, а он
                // уже считается по вложениям. Добавили картинку — надпись поедет следом.
                var canDownload = ArticleAccess.CanDownload(row.Visibility, ArticleAccess.RoleOf(user),
                                                            settings.Download);
                var asZip = files.Attachments(slug).Any();

                return pages.Render("article.html", new()
                {
                    ["page_title"] = parsed.FrontMatter.Title ?? slug,
                    ["description"] = parsed.FrontMatter.Description,
                    ["site"] = SiteModel(settings),
                    ["article"] = new Dictionary<string, object?>
                    {
                        ["slug"] = slug,
                        ["title"] = parsed.FrontMatter.Title ?? slug,
                        ["description"] = parsed.FrontMatter.Description,
                        ["date"] = parsed.FrontMatter.Date?.ToString("yyyy-MM-dd"),
                        ["html"] = body,
                        ["is_shared"] = row.Visibility == ArticleVisibility.Shared,
                        ["download_url"] = canDownload ? $"/download/{slug}" : null,
                        ["download_label"] = asZip ? ".zip" : ".md",
                    },
                    ["nav"] = Navigation(db, currentSlug: slug, isOwner),
                    ["backlinks"] = Backlinks(db, row, isOwner, articles),
                    ["user"] = UserModel(user, login: LoginPlaceholder),
                    // Плейсхолдер, не настоящий токен: страница кэшируется по slug и общая для всех
                    // гостей, а токен привязан к cookie конкретной сессии — см. Replace ниже.
                    ["antiforgery"] = AntiforgeryHtml.Placeholder,
                    // Тем же приёмом: ссылка меняется без правки статьи, в кэше ей не место.
                    ["share_panel"] = SharePanel.Placeholder,
                });
            });

            html = html.Replace(AntiforgeryHtml.Placeholder, AntiforgeryHtml.Field(antiforgery, context));
            html = html.Replace(SharePanel.Placeholder,
                SharePanel.Render(pages, db, slug, antiforgery, context, user,
                                  ArticleAccess.CanShare(row.Visibility, ArticleAccess.RoleOf(user))));
            // Последней: логин вводит сам человек, плейсхолдеры внутри него заменять нельзя.
            html = html.Replace(LoginPlaceholder, WebUtility.HtmlEncode(user.Identity?.Name ?? ""));
            return Results.Content(html, "text/html; charset=utf-8");
        });

        group.MapGet("/{slug}/{*file}", (string slug, string file, ArticleFiles files, PageRenderer pages,
                                         SamizdatDbContext db, SiteSettings settings, ClaimsPrincipal user,
                                         IAntiforgery antiforgery, HttpContext context, Translator text) =>
        {
            // Доступ проверяется до выдачи файла, иначе вложения закрытой статьи уходят в обход страницы.
            var row = db.Articles.Find(slug);
            if (row is null) return NotFound(pages, db, settings, user, antiforgery, context, text);
            if (!ArticleAccess.CanRead(row.Visibility, ArticleAccess.RoleOf(user)))
                return Forbidden(pages, db, settings, user, antiforgery, context, text);

            var path = files.AttachmentPath(slug, file);
            if (path is null) return NotFound(pages, db, settings, user, antiforgery, context, text);

            return AttachmentFile.Serve(context, path);
        });

        // Вне группы и без авторизации: css нужен странице входа.
        app.MapGet("/assets/{*file}", (string file, IThemeSource theme) => Asset(theme, $"assets/{file}"))
            .AllowAnonymous().AllowDuringSetup();

        // Скрипты ядра берутся только из сборки: тема не может их подменить.
        app.MapGet("/_app/{*file}", (string file) => AppAsset($"assets/{file}"))
            .AllowAnonymous().AllowDuringSetup();

        // Отдельный путь, не под /assets/: там уже стоит маршрут файлов темы.
        // Гостю по share-ссылке фон тоже нужен, поэтому без пароля.
        app.MapGet("/background", (BackgroundFile background, ILogger<Program> logger, HttpContext context) =>
        {
            // Отдаём загруженный файл, а не имя из настроек: в галерее настроек картинка видна
            // плиткой и тогда, когда фоном стоит цвет или картинка из набора.
            var name = background.Current();
            try
            {
                if (name is null || background.Open(name) is not { } found) return Results.NotFound();

                // Адрес несёт ?v=<mtime файла>, значит байты по одному адресу не меняются — кэшировать
                // можно надолго. private, не public: сайт закрыт, общему кэшу перед ним (Апач, KeenDNS,
                // в будущем CDN) картинка не нужна. Не immutable: версия — mtime, а не хэш содержимого,
                // и восстановление фона из бэкапа с сохранением времени оставило бы в браузере старую
                // картинку на год.
                context.Response.Headers.CacheControl = "private, max-age=2592000";

                return Results.Stream(found.Content, found.ContentType,
                    lastModified: found.LastWrite,
                    entityTag: new EntityTagHeaderValue($"\"{found.LastWrite.Ticks}\""));
            }
            catch (IOException error)
            {
                // catch (IOException) — не только гонка File.Exists/File.OpenRead внутри Open (снесли
                // заменой фона или вручную): сюда же попадёт и настоящий сбой диска. Гостю в обоих
                // случаях отвечаем 404, но сбой стоит видеть в логе, а не терять молча.
                logger.LogWarning(error, "Не удалось открыть фон {Name}", name);
                return Results.NotFound();
            }
        }).AllowAnonymous().AllowDuringSetup();

        return group;
    }

    static IResult Asset(IThemeSource source, string path)
    {
        var stream = source.OpenRead(path);
        if (stream is null) return Results.NotFound();

        var type = ContentTypes.TryGetContentType(path, out var found) ? found : "application/octet-stream";
        return Results.Stream(stream, type);
    }

    // ETag — хэш содержимого: версия сборки одна на все выпуски и смену файла не покажет.
    // На совпавший If-None-Match Results.Stream сам отвечает 304.
    static IResult AppAsset(string path)
    {
        var stream = EmbeddedThemeSource.App.OpenRead(path);
        if (stream is null) return Results.NotFound();

        var tag = AppTags.GetOrAdd(path,
            _ => new EntityTagHeaderValue($"\"{Convert.ToHexString(SHA256.HashData(stream))}\""));
        stream.Position = 0;
        var type = ContentTypes.TryGetContentType(path, out var found) ? found : "application/octet-stream";
        return Results.Stream(stream, type, entityTag: tag);
    }

    static IResult NotFound(PageRenderer pages, SamizdatDbContext db, SiteSettings settings, ClaimsPrincipal user,
                            IAntiforgery antiforgery, HttpContext context, Translator text)
        => Results.Content(pages.Render("404.html", new()
        {
            ["page_title"] = text["error.not_found.title"],
            ["site"] = SiteModel(settings),
            ["nav"] = Navigation(db, currentSlug: null, ArticleAccess.IsOwner(user)),
            ["user"] = UserModel(user),
            ["antiforgery"] = AntiforgeryHtml.Field(antiforgery, context),
        }), "text/html; charset=utf-8", statusCode: 404);

    static IResult Forbidden(PageRenderer pages, SamizdatDbContext db, SiteSettings settings, ClaimsPrincipal user,
                             IAntiforgery antiforgery, HttpContext context, Translator text)
        => Results.Content(pages.Render("403.html", new()
        {
            ["page_title"] = text["error.forbidden.title"],
            ["site"] = SiteModel(settings),
            ["nav"] = Navigation(db, currentSlug: null, ArticleAccess.IsOwner(user)),
            ["user"] = UserModel(user),
            ["antiforgery"] = AntiforgeryHtml.Field(antiforgery, context),
        }), "text/html; charset=utf-8", statusCode: 403);

    internal static Dictionary<string, object?> SiteModel(SiteSettings settings) => new()
    {
        ["title"] = settings.Title,
        ["icon_alt"] = settings.TitleOrDefault,
        ["show_title"] = settings.ShowTitle,
        ["color_scheme"] = settings.ColorScheme,
        ["background_url"] = settings.BackgroundUrl,
        ["background_color"] = settings.BackgroundColor,
    };

    internal static Dictionary<string, object?> UserModel(ClaimsPrincipal user, string? login = null) => new()
    {
        ["login"] = login ?? user.Identity!.Name,
        ["is_owner"] = ArticleAccess.IsOwner(user),
    };

    /// Кто ссылается на эту статью. Блок лежит внутри кэша страницы и обновляется вместе с
    /// отпечатком каталога: тот меняется при выкладке или удалении статьи, а также после reindex —
    /// у CatalogFingerprint для этого своя метка в настройках.
    static List<Dictionary<string, object?>> Backlinks(SamizdatDbContext db, ArticleRow target, bool isOwner,
                                                        DbArticleLookup articles)
    {
        // Ссылку по имени файла засчитываем, только если рендер сам привёл бы её сюда. Иначе блок
        // показал бы источник, где эта ссылка ведёт на статью со slug, равным этому имени.
        List<string> aliases = [target.Slug];
        if (target.NoteName is { } name && name != target.Slug && articles.Resolve(name) == target.Slug)
            aliases.Add(name);

        return db.Articles
            .Where(article => article.Slug != target.Slug
                              && db.ArticleLinks.Any(link => link.FromSlug == article.Slug
                                                             && aliases.Contains(link.ToSlug)))
            .OrderBy(article => article.Title)
            .Select(article => new { article.Slug, article.Title, article.Visibility })
            .ToList()
            .Select(article => new Dictionary<string, object?>
            {
                ["slug"] = article.Slug,
                ["title"] = article.Title,
                // Закрытый источник читателю — строка без ссылки, как такая статья выглядит в дереве.
                ["as_link"] = isOwner || article.Visibility == ArticleVisibility.Shared,
            })
            .ToList();
    }

    internal static Dictionary<string, object?> Navigation(SamizdatDbContext db, string? currentSlug,
                                                           bool isOwner = true)
    {
        var entries = db.Articles
            .OrderBy(article => article.Folder).ThenBy(article => article.Title)
            .Select(article => new ArticleEntry(article.Folder, article.Slug, article.Title,
                                                article.Visibility == ArticleVisibility.Shared))
            .ToList();

        return ToModel(ArticleTree.Build(entries, currentSlug), isOwner);
    }

    static Dictionary<string, object?> ToModel(TreeNode node, bool isOwner) => new()
    {
        ["name"] = node.Name,
        ["path"] = node.Path,
        ["has_current"] = node.HasCurrent,
        ["folders"] = node.Folders.Select(folder => ToModel(folder, isOwner)).ToList(),
        ["articles"] = node.Articles.Select(article => new Dictionary<string, object?>
        {
            ["slug"] = article.Slug,
            ["title"] = article.Title,
            ["is_current"] = article.IsCurrent,
            ["is_shared"] = article.IsShared,
            // Ссылку рисуем только на то, что этот зритель откроет: у читателя закрытая статья
            // остаётся строкой с заголовком.
            ["as_link"] = isOwner || article.IsShared,
        }).ToList(),
    };
}
