using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Samizdat.Server.Data;

namespace Samizdat.Server.Tests;

/// Меню статьи в шапке присылает POST /delete: маршрут и общее с API удаление. Разметка меню —
/// в ArticleMenuTests.
[Collection("db")]
public class ArticleDeleteTests : IDisposable
{
    readonly DatabaseFixture database;
    readonly string dataRoot = Directory.CreateTempSubdirectory("samizdat-data").FullName;

    public ArticleDeleteTests(DatabaseFixture database) => this.database = database;

    public void Dispose() => Directory.Delete(dataRoot, recursive: true);

    [Fact]
    public async Task Owner_deletes_an_article_with_its_files_and_guest_links()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        await AddArticle(factory, "tayna", ArticleVisibility.Private);
        await File.WriteAllBytesAsync(Path.Combine(dataRoot, "articles", "tayna", "ezh.png"), [1, 2, 3]);
        await AddGuestLink(factory, "tayna");
        var client = await TestLogin.AsOwner(factory);

        var answer = await TestLogin.Post(client, "/delete", new() { ["slug"] = "tayna" });

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal("/", answer.Headers.Location?.ToString());
        Assert.False(Directory.Exists(Path.Combine(dataRoot, "articles", "tayna")));
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SamizdatDbContext>();
            Assert.Empty(db.Articles);
            Assert.Empty(db.ShareLinks);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/tayna")).StatusCode);
        Assert.DoesNotContain("href=\"/tayna\"", await client.GetStringAsync("/"));
    }

    [Fact]
    public async Task Reader_does_not_delete_an_article()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        await AddArticle(factory, "otkrytaya", ArticleVisibility.Shared);
        var client = await TestLogin.AsReader(factory);

        var answer = await TestLogin.Post(client, "/delete", new() { ["slug"] = "otkrytaya" });

        Assert.Equal(HttpStatusCode.Forbidden, answer.StatusCode);
        Assert.True(Directory.Exists(Path.Combine(dataRoot, "articles", "otkrytaya")));
    }

    // Токен формы достаётся и без входа — со страницы входа. Роль всё равно проверяется.
    [Fact]
    public async Task Visitor_without_a_session_does_not_delete_an_article()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        await AddArticle(factory, "tayna", ArticleVisibility.Private);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var (name, value) = TestLogin.AntiforgeryToken(await client.GetStringAsync("/login"));

        var answer = await client.PostAsync("/delete",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["slug"] = "tayna", [name] = value }));

        Assert.Equal(HttpStatusCode.Forbidden, answer.StatusCode);
        Assert.True(Directory.Exists(Path.Combine(dataRoot, "articles", "tayna")));
    }

    [Fact]
    public async Task Delete_without_the_form_token_is_refused()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        await AddArticle(factory, "tayna", ArticleVisibility.Private);
        var client = await TestLogin.AsOwner(factory);

        var answer = await client.PostAsync("/delete",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["slug"] = "tayna" }));

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.True(Directory.Exists(Path.Combine(dataRoot, "articles", "tayna")));
    }

    // Второй щелчок или вторая вкладка: статья уже ушла, ошибки быть не должно.
    [Fact]
    public async Task Delete_of_an_article_that_is_already_gone_opens_the_main_page()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        var client = await TestLogin.AsOwner(factory);

        var answer = await TestLogin.Post(client, "/delete", new() { ["slug"] = "netu" });

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal("/", answer.Headers.Location?.ToString());
    }

    // Плохой slug не должен доходить до диска: ".." вывел бы удаление за пределы папки статей.
    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData("../tayna")]
    [InlineData("a/b")]
    public async Task Bad_slug_is_refused_and_touches_nothing(string slug)
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        await AddArticle(factory, "tayna", ArticleVisibility.Private);
        var client = await TestLogin.AsOwner(factory);

        var answer = await TestLogin.Post(client, "/delete", new() { ["slug"] = slug });

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.True(File.Exists(Path.Combine(dataRoot, "articles", "tayna", "index.md")));
    }

    // В адресе возврата slug больше нет, но сам slug едет формой и должен дойти до базы.
    [Fact]
    public async Task Article_with_a_non_latin_slug_is_deleted()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        await AddArticle(factory, "日本語", ArticleVisibility.Private);
        var client = await TestLogin.AsOwner(factory);

        var answer = await TestLogin.Post(client, "/delete", new() { ["slug"] = "日本語" });

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal("/", answer.Headers.Location?.OriginalString);
        Assert.False(Directory.Exists(Path.Combine(dataRoot, "articles", "日本語")));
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

    async Task AddArticle(WebApplicationFactory<Program> factory, string slug, ArticleVisibility visibility)
    {
        var folder = Path.Combine(dataRoot, "articles", slug);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "index.md"), "---\ntitle: Тайна\n---\n\nТекст.\n");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SamizdatDbContext>();
        db.Articles.Add(new ArticleRow
        {
            Slug = slug, Title = "Тайна", ContentHash = $"hash-{slug}", Visibility = visibility,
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
