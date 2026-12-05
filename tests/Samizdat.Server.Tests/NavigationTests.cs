using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Samizdat.Server.Auth;
using Samizdat.Server.Data;

namespace Samizdat.Server.Tests;

[Collection("db")]
public class NavigationTests : IDisposable
{
    readonly DatabaseFixture database;
    readonly string dataRoot = Directory.CreateTempSubdirectory("samizdat-data").FullName;

    public NavigationTests(DatabaseFixture database)
    {
        this.database = database;
        database.ResetDatabase();
    }

    WebApplicationFactory<Program> StartFactory()
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Samizdat:DataRoot", dataRoot);
            builder.UseSetting("ConnectionStrings:Postgres", database.ConnectionString);
            // Слежение за файлом настроек тут не нужно: тесты поднимают десятки хостов,
            // и наблюдатели inotify упираются в системный лимит.
            builder.UseSetting("hostBuilder:reloadConfigOnChange", "false");
        });
    }

    HttpClient LoginClient(WebApplicationFactory<Program> factory)
    {
        var login = $"owner-{Guid.NewGuid():N}";
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SamizdatDbContext>();
            db.Users.Add(new UserRow
            {
                Login = login,
                PasswordHash = PasswordHasher.Hash("тайна-тайна"),
                Role = UserRole.Owner,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            db.SaveChanges();
        }

        var client = factory.CreateClient();
        TestLogin.PostLogin(client, login, "тайна-тайна").Wait();
        return client;
    }

    HttpClient StartApiClient(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SamizdatDbContext>();
        var owner = new UserRow
        {
            Login = $"owner-{Guid.NewGuid():N}",
            PasswordHash = PasswordHasher.Hash("тайна-тайна"),
            Role = UserRole.Owner,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Users.Add(owner);
        db.SaveChanges();

        var token = ApiToken.Create();
        db.ApiTokens.Add(new ApiTokenRow
        {
            UserId = owner.Id,
            TokenHash = ApiToken.HashOf(token),
            CreatedAt = DateTimeOffset.UtcNow,
        });
        db.SaveChanges();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    void WriteArticle(string slug, string text)
    {
        var folder = Path.Combine(dataRoot, "articles", slug);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "index.md"), text);
    }

    void Register(WebApplicationFactory<Program> factory, string slug, string title, string folder = "")
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SamizdatDbContext>();
        db.Articles.Add(new ArticleRow
        {
            Slug = slug, Title = title, Folder = folder, ContentHash = "x", UpdatedAt = DateTimeOffset.UtcNow,
        });
        db.SaveChanges();
    }

    static MultipartFormDataContent Article(string markdown)
        => new() { { new ByteArrayContent(Encoding.UTF8.GetBytes(markdown)), "index.md", "index.md" } };

    [Fact]
    public async Task Tree_shows_every_article_title_on_the_index_page()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        WriteArticle("b", "---\ntitle: Bravo\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        Register(factory, "b", "Bravo");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/");

        Assert.Contains("id=\"nav-tree\"", html);
        Assert.Contains("Alpha", html);
        Assert.Contains("Bravo", html);
    }

    [Fact]
    public async Task Tree_shows_every_article_title_on_an_article_page()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        WriteArticle("b", "---\ntitle: Bravo\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        Register(factory, "b", "Bravo");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/a");

        Assert.Contains("id=\"nav-tree\"", html);
        Assert.Contains("Alpha", html);
        Assert.Contains("Bravo", html);
    }

    [Fact]
    public async Task Tree_shows_the_folder_from_the_article_row()
    {
        WriteArticle("immich", "---\ntitle: Immich\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "immich", "Immich", folder: "PROXMOX");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/immich");

        Assert.Contains("PROXMOX", html);
    }

    [Fact]
    public async Task Current_article_is_marked_and_others_are_not()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        WriteArticle("b", "---\ntitle: Bravo\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        Register(factory, "b", "Bravo");
        var client = LoginClient(factory);

        var onA = await client.GetStringAsync("/a");
        var onB = await client.GetStringAsync("/b");

        Assert.Contains("href=\"/a\" aria-current=\"page\"", onA);
        Assert.DoesNotContain("href=\"/b\" aria-current=\"page\"", onA);
        Assert.Contains("href=\"/b\" aria-current=\"page\"", onB);
        Assert.DoesNotContain("href=\"/a\" aria-current=\"page\"", onB);
    }

    [Fact]
    public async Task New_article_appears_in_the_menu_of_an_already_rendered_page()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var pages = LoginClient(factory);
        var api = StartApiClient(factory);

        var before = await pages.GetStringAsync("/a");
        Assert.DoesNotContain("Nova", before);

        await api.PutAsync("/api/articles/c", Article("---\ntitle: Nova\n---\nтекст\n"));
        var after = await pages.GetStringAsync("/a");

        Assert.Contains("Nova", after);
    }

    [Fact]
    public async Task Deleted_article_disappears_from_the_menu()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        WriteArticle("b", "---\ntitle: Bravo\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        Register(factory, "b", "Bravo");
        var pages = LoginClient(factory);
        var api = StartApiClient(factory);

        var before = await pages.GetStringAsync("/a");
        Assert.Contains("Bravo", before);

        await api.DeleteAsync("/api/articles/b");
        var after = await pages.GetStringAsync("/a");

        Assert.DoesNotContain("Bravo", after);
    }

    [Fact]
    public async Task Not_found_page_still_shows_the_tree()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var response = await client.GetAsync("/нет-такой");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("id=\"nav-tree\"", html);
        Assert.Contains("Alpha", html);
    }

    [Fact]
    public async Task Forbidden_page_still_shows_the_tree()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var reader = await TestLogin.AsReader(factory);

        var response = await reader.GetAsync("/a");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("id=\"nav-tree\"", html);
    }

    [Fact]
    public async Task Login_page_has_no_menu_for_the_anonymous_visitor()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = factory.CreateClient();

        var html = await client.GetStringAsync("/login");

        Assert.DoesNotContain("id=\"nav-tree\"", html);
        Assert.DoesNotContain("Alpha", html);
    }

    [Fact]
    public async Task Sidebar_is_present_on_the_index_and_article_pages()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var index = await client.GetStringAsync("/");
        var article = await client.GetStringAsync("/a");

        Assert.Contains("<aside class=\"sidebar\"", index);
        Assert.Contains("<aside class=\"sidebar\"", article);
    }

    [Fact]
    public async Task Folder_is_rendered_as_a_details_element()
    {
        WriteArticle("immich", "---\ntitle: Immich\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "immich", "Immich", folder: "PROXMOX");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/immich");

        Assert.Contains("<details class=\"nav-folder\" data-path=\"PROXMOX\"", html);
    }

    [Fact]
    public async Task Folder_holding_the_current_article_is_open()
    {
        WriteArticle("immich", "---\ntitle: Immich\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "immich", "Immich", folder: "PROXMOX");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/immich");

        Assert.Contains("data-path=\"PROXMOX\" open>", html);
    }

    [Fact]
    public async Task Folder_without_the_current_article_stays_closed()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        WriteArticle("immich", "---\ntitle: Immich\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        Register(factory, "immich", "Immich", folder: "PROXMOX");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/a");

        Assert.Contains("data-path=\"PROXMOX\">", html);
        Assert.DoesNotContain("data-path=\"PROXMOX\" open>", html);
    }

    [Fact]
    public async Task Sidebar_has_a_search_filter_field()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/");

        Assert.Contains("type=\"search\"", html);
    }

    [Fact]
    public async Task Sidebar_script_is_linked_on_the_page()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/");

        Assert.Contains("/_app/sidebar.js", html);
    }

    [Fact]
    public async Task Sidebar_script_file_is_served()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var response = await client.GetAsync("/_app/sidebar.js");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Soft_navigation_script_is_linked_on_the_page()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/");

        Assert.Contains("<script src=\"/_app/navigation.js\" defer></script>", html);
    }

    [Fact]
    public async Task Soft_navigation_script_is_served_as_javascript()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var response = await client.GetAsync("/_app/navigation.js");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("javascript", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Core_script_is_served_to_a_guest_as_javascript()
    {
        var client = StartFactory().CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/_app/forms.js");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("javascript", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Core_file_carries_the_hash_of_its_content_as_etag()
    {
        var client = StartFactory().CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/_app/forms.js");
        var body = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.ETag!.IsWeak);
        Assert.Equal($"\"{Convert.ToHexString(SHA256.HashData(body))}\"", response.Headers.ETag!.Tag);
    }

    [Fact]
    public async Task Core_file_with_a_matching_etag_gets_304()
    {
        var client = StartFactory().CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var first = await client.GetAsync("/_app/forms.js");

        var repeat = new HttpRequestMessage(HttpMethod.Get, "/_app/forms.js");
        repeat.Headers.IfNoneMatch.Add(first.Headers.ETag!);
        var second = await client.SendAsync(repeat);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        Assert.Equal(first.Headers.ETag, second.Headers.ETag);
    }

    [Fact]
    public async Task Theme_file_stays_without_etag()
    {
        var client = StartFactory().CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/assets/style.css");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.ETag);
    }

    [Fact]
    public async Task Image_viewer_script_is_linked_on_the_article_page()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/a");

        Assert.Contains("<script src=\"/_app/lightbox.js\" defer></script>", html);
    }

    [Fact]
    public async Task Image_viewer_script_is_served_to_a_guest_as_javascript()
    {
        var client = StartFactory().CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/_app/lightbox.js");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("javascript", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Mermaid_is_served_from_the_core_as_javascript()
    {
        var client = StartFactory().CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/_app/vendor/mermaid.min.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("javascript", response.Content.Headers.ContentType?.MediaType);
        // Сборка IIFE сама ставит window.mermaid: diagrams.js грузит её обычным тегом <script>.
        Assert.Contains("globalThis[\"mermaid\"] =", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Diagram_script_is_linked_on_the_article_page()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/a");

        Assert.Contains("<script src=\"/_app/diagrams.js\" defer></script>", html);
    }

    [Fact]
    public async Task Diagram_script_is_served_to_a_guest_as_javascript()
    {
        var client = StartFactory().CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/_app/diagrams.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("javascript", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Highlight_script_is_linked_on_the_article_page()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/a");

        Assert.Contains("<script src=\"/_app/highlight.js\" defer></script>", html);
    }

    [Fact]
    public async Task Highlight_library_is_served_from_the_core_as_javascript()
    {
        var client = StartFactory().CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/_app/vendor/highlight.min.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("javascript", response.Content.Headers.ContentType?.MediaType);
    }
    [Fact]
    public async Task Formula_script_is_linked_on_the_article_page()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/a");

        Assert.Contains("<script src=\"/_app/formulas.js\" defer></script>", html);
    }

    [Fact]
    public async Task Katex_files_are_served_from_the_core()
    {
        var client = StartFactory().CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/_app/vendor/katex/katex.min.js")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/_app/vendor/katex/katex.min.css")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/_app/vendor/katex/fonts/KaTeX_Main-Regular.woff2")).StatusCode);
    }
    [Fact]
    public async Task Layout_script_is_linked_in_the_head_without_defer()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/");

        var script = html.IndexOf("<script src=\"/_app/layout.js\"></script>", StringComparison.Ordinal);
        Assert.InRange(script, 0, html.IndexOf("</head>", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Layout_script_is_served_to_a_guest_as_javascript()
    {
        var client = StartFactory().CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/_app/layout.js");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("javascript", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Page_with_the_tree_has_the_sidebar_and_reading_buttons()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "Alpha");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/a");

        Assert.Contains("id=\"sidebar-toggle\"", html);
        Assert.Contains("id=\"reading-toggle\"", html);
    }

    [Fact]
    public async Task Settings_page_has_no_sidebar_or_reading_button()
    {
        var factory = StartFactory();
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/settings");

        Assert.Contains("class=\"sidebar\"", html);
        Assert.DoesNotContain("sidebar-toggle", html);
        Assert.DoesNotContain("reading-toggle", html);
    }

    [Fact]
    public async Task Article_title_is_escaped_in_the_menu()
    {
        WriteArticle("a", "---\ntitle: Alpha\n---\nтекст\n");
        var factory = StartFactory();
        Register(factory, "a", "<script>alert(1)</script>");
        var client = LoginClient(factory);

        var html = await client.GetStringAsync("/");

        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
    }

    public void Dispose() => Directory.Delete(dataRoot, recursive: true);
}
