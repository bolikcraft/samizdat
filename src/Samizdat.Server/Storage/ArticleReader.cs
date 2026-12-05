using Samizdat.Core;
using Samizdat.Core.Rendering;

namespace Samizdat.Server.Storage;

/// <summary>
/// Читает тело статьи с диска для вставки в другую статью.
/// </summary>
public sealed class ArticleReader(ArticleFiles files) : IArticleReader
{
    public string? Body(string slug)
    {
        if (files.ReadMarkdown(slug) is not { } text) return null;
        try { return FrontMatterParser.Parse(text).Body; }
        catch (FrontMatterException) { return null; }
    }
}
