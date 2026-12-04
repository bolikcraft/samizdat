using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Samizdat.Server.Data;

namespace Samizdat.Server.Tests;

/// Меню действий статьи в шапке: разметка layout.html, строки языков и токен формы меню.
/// Маршрут удаления — в ArticleDeleteTests.
[Collection("db")]
public class ArticleMenuTests : IDisposable
{
    readonly DatabaseFixture database;
    readonly string dataRoot = Directory.CreateTempSubdirectory("samizdat-data").FullName;

    // {0} — заголовок статьи.
    const string Confirm = "data-confirm=\"Delete “{0}” from the site? The guest links to it stop working.\" data-confirm-cancel=\"Cancel\"";

    public ArticleMenuTests(DatabaseFixture database) => this.database = database;

    public void Dispose() => Directory.Delete(dataRoot, recursive: true);

    // Сайт в тестах английский.
    [Fact]
    public async Task Owner_sees_the_menu_on_an_article_page()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        await AddArticle(factory, "tayna", "Тайна");
        var client = await TestLogin.AsOwner(factory);

        var html = await client.GetStringAsync("/tayna");

        // Меню в шапке, вне <main>: мягкий переход меняет только детей <main>.
        Assert.True(html.IndexOf("class=\"article-menu\"", StringComparison.Ordinal)
                    < html.IndexOf("<main>", StringComparison.Ordinal));
        Assert.Contains("<details class=\"article-menu\">", html);
        Assert.Contains("<summary title=\"Article actions\">⋯<span class=\"menu-label\">Article actions</span></summary>", html);
        Assert.Contains("<form method=\"post\" action=\"/delete\" " + Confirm.Replace("{0}", "Тайна"), html);
        Assert.Contains("<input type=\"hidden\" name=\"slug\" value=\"tayna\">", html);
        Assert.Contains("<button type=\"submit\">Delete</button>", html);
    }

    [Fact]
    public async Task Menu_is_hidden_on_a_page_without_an_article()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        var client = await TestLogin.AsOwner(factory);

        var html = await client.GetStringAsync("/");

        // Элемент остаётся на странице: скрипт мягкого перехода заменяет его меню открытой статьи.
        Assert.Contains("<details class=\"article-menu\" hidden>", html);
        Assert.DoesNotContain("action=\"/delete\"", html);
    }

    [Fact]
    public async Task Reader_and_guest_have_no_menu()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        await AddArticle(factory, "otkrytaya", "Открытая");
        await AddGuestLink(factory, "otkrytaya");
        var reader = await TestLogin.AsReader(factory);
        using var guest = factory.CreateClient();

        Assert.DoesNotContain("article-menu", await reader.GetStringAsync("/otkrytaya"));
        Assert.DoesNotContain("article-menu", await guest.GetStringAsync("/s/tokentokentoken123456"));
    }

    // Заголовок идёт в атрибут: кавычка или < разломали бы разметку.
    [Fact]
    public async Task Question_keeps_quotes_and_angle_brackets_escaped()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        await AddArticle(factory, "tayna", "Про \"ежей\" <b>и</b>");
        var client = await TestLogin.AsOwner(factory);

        var html = await client.GetStringAsync("/tayna");

        Assert.Contains(Confirm.Replace("{0}", "Про &quot;ежей&quot; &lt;b&gt;и&lt;/b&gt;"), html);
    }

    // Страница статьи лежит в кэше, а токен формы меню подставляется при отдаче. Берём первое
    // скрытое поле после начала формы: это поле меню, а не формы видимости.
    [Fact]
    public async Task Token_of_the_menu_form_on_a_cached_page_is_accepted()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        await AddArticle(factory, "tayna", "Тайна");
        var client = await TestLogin.AsOwner(factory);

        await client.GetStringAsync("/tayna");
        var cached = await client.GetStringAsync("/tayna");
        var start = cached.IndexOf("action=\"/delete\"", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var (name, value) = TestLogin.AntiforgeryToken(cached[start..]);

        var answer = await client.PostAsync("/delete",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["slug"] = "tayna", [name] = value }));

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal("/", answer.Headers.Location?.ToString());
    }

    WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Samizdat:DataRoot", dataRoot);
            builder.UseSetting("ConnectionStrings:Postgres", database.ConnectionString);
            // Слежение за файлом настроек тут не нужно: тесты поднимают десятки хостов,
            // и наблюдатели inotify упираются в системный лимит.
            builder.UseSetting("hostBuilder:reloadConfigOnChange", "false");
        });

    async Task AddArticle(WebApplicationFactory<Program> factory, string slug, string title)
    {
        var folder = Path.Combine(dataRoot, "articles", slug);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "index.md"), $"---\ntitle: {title}\n---\n\nТекст.\n");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SamizdatDbContext>();
        db.Articles.Add(new ArticleRow
        {
            Slug = slug, Title = title, ContentHash = $"hash-{slug}", Visibility = ArticleVisibility.Shared,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    static async Task AddGuestLink(WebApplicationFactory<Program> factory, string slug)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SamizdatDbContext>();
        db.ShareLinks.Add(new ShareLinkRow
        {
            Token = "tokentokentoken123456", Slug = slug, CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
    }
}
