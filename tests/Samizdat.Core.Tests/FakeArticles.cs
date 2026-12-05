using Samizdat.Core.Rendering;

namespace Samizdat.Core.Tests;

/// Статьи «на сервере» для тестов рендера: имя заметки → slug. Ищет как сервер: папку и якорь
/// цели отбрасывает.
public sealed class FakeArticles(params (string Name, string Slug)[] notes) : IArticleLookup
{
    public string? Resolve(string target)
    {
        var candidates = WikiLinkTarget.Candidates(target);
        return notes.FirstOrDefault(note => candidates.Contains(note.Name) || candidates.Contains(note.Slug)).Slug;
    }
}
