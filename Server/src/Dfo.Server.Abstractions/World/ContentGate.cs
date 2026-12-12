namespace Dfo.Server.Abstractions.World;

public enum GatedContentKind
{
    Dungeon,
    Quest,
    Town,
}

/// <summary>A dungeon, quest or town by its content ID; the kind keeps the three ID spaces apart.</summary>
public readonly record struct GatedContent(GatedContentKind Kind, int Id)
{
    public static GatedContent Dungeon(int id) => new(GatedContentKind.Dungeon, id);
    public static GatedContent Quest(int id) => new(GatedContentKind.Quest, id);
    public static GatedContent Town(int id) => new(GatedContentKind.Town, id);
}

/// <summary>
/// The one server authority on whether scheduled content is open (Document/ManagedEvents.md). Content that no managed
/// event controls is always open, so a content service asks about its own ID without knowing which event schedules it.
/// </summary>
public interface IContentGate
{
    ValueTask<bool> IsAvailableAsync(GatedContent content, DateTimeOffset at, CancellationToken ct);
}
