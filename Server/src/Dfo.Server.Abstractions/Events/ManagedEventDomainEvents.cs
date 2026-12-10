using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Events;

public sealed record ManagedEventConfigurationChanged(int EventId, long Revision) : IDomainEvent;

/// <summary>
/// A managed event's progress for one character changed in a committed transaction. The framework refreshes
/// that character's client with <see cref="EventRefreshReason.EventSignal"/> of the same event and kind.
/// </summary>
public sealed record ManagedEventProgressChanged(CharacterId Character, int EventId, string Kind) : IDomainEvent
{
    /// <summary>Progress a settled dungeon clear advanced.</summary>
    public const string DungeonClearKind = "dungeon-clear";
}
