namespace Samizdat.Core.Rendering;

/// <summary>
/// Отдаёт тело другой статьи для вставки <c>![[Заметка]]</c>.
/// </summary>
public interface IArticleReader
{
    /// <summary>
    /// Тело статьи без шапки; null — статьи нет или шапка не читается.
    /// </summary>
    string? Body(string slug);
}
