using System.Text;
using Samizdat.Server.Storage;

namespace Samizdat.Server.Tests;

/// Читатель тел статей для вставок: шапка снята, битая шапка и отсутствие статьи не падают.
public class ArticleReaderTests : IDisposable
{
    readonly string dataRoot = Directory.CreateTempSubdirectory("samizdat-reader").FullName;
    readonly ArticleFiles files;

    public ArticleReaderTests() => files = new ArticleFiles(dataRoot);

    public void Dispose() => Directory.Delete(dataRoot, recursive: true);

    [Fact]
    public void Body_is_the_text_after_the_front_matter()
    {
        files.Replace("a", Encoding.UTF8.GetBytes("---\ntitle: A\n---\n\nтекст"), []);

        var body = new ArticleReader(files).Body("a");

        Assert.NotNull(body);
        Assert.DoesNotContain("title", body);
        Assert.Contains("текст", body);
    }

    [Fact]
    public void Broken_front_matter_gives_no_body()
    {
        files.Replace("b", Encoding.UTF8.GetBytes("---\ntitle: {{title}}\n---\nnскрыто"), []);

        Assert.Null(new ArticleReader(files).Body("b"));
    }

    [Fact]
    public void Missing_article_gives_no_body()
        => Assert.Null(new ArticleReader(files).Body("net"));
}
