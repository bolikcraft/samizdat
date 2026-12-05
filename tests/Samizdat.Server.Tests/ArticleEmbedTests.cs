using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Samizdat.Server.Data;

namespace Samizdat.Server.Tests;

/// Вставка заметки на странице статьи: текст виден, закрытая статья читателю не показывается.
[Collection("db")]
public class ArticleEmbedTests(DatabaseFixture database) : IDisposable
{
    readonly string dataRoot = Directory.CreateTempSubdirectory("samizdat-data").FullName;

    public void Dispose() => Directory.Delete(dataRoot, recursive: true);

    WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Samizdat:DataRoot", dataRoot);
            builder.UseSetting("ConnectionStrings:Postgres", database.ConnectionString);
            builder.UseSetting("hostBuilder:reloadConfigOnChange", "false");
        });

    [Fact]
    public async Task Article_shows_the_text_of_an_embedded_article()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        var api = TestPublisher.ClientWithToken(factory);
        (await TestPublisher.Push(api, "vstavlennaya", "---\ntitle: Вставленная\n---\n\nтекст вставленной статьи")).EnsureSuccessStatusCode();
        (await TestPublisher.Push(api, "osnovnaya", "---\ntitle: Основная\n---\n\n![[Вставленная]]")).EnsureSuccessStatusCode();

        var client = await TestLogin.AsOwner(factory);
        var html = await client.GetStringAsync("/osnovnaya");

        Assert.Contains("<div class=\"embed\">", html);
        Assert.Contains("текст вставленной статьи", html);
    }

    [Fact]
    public async Task Reader_sees_no_private_article_embedded_in_a_shared_one()
    {
        database.ResetDatabase();
        using var factory = CreateFactory();
        await AddArticle(factory, "vstavlennaya", ArticleVisibility.Private, "текст вставленной статьи");
        await AddArticle(factory, "osnovnaya", ArticleVisibility.Shared, "![[Vstavlennaya]]");

        var client = await TestLogin.AsReader(factory);
        var html = await client.GetStringAsync("/osnovnaya");

        Assert.DoesNotContain("текст вставленной статьи", html);
    }

    async Task AddArticle(WebApplicationFactory<Program> factory, string slug, ArticleVisibility visibility,
                          string? body = null, string title = "Тайна")
    {
        var folder = Path.Combine(dataRoot, "articles", slug);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "index.md"),
            $"---\ntitle: {title}\n---\n\n{body ?? "Текст."}\n");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SamizdatDbContext>();
        db.Articles.Add(new ArticleRow
        {
            Slug = slug, Title = title, ContentHash = $"hash-{slug}", Visibility = visibility,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
    }
}
