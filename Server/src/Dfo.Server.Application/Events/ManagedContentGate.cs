using System.Collections.Frozen;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>Registration keeps controlled content disjoint, so each gated ID has at most one owning event.</summary>
internal sealed class ManagedContentGate(ManagedEventConfigurationDomainService configurations) : IContentGate
{
    private readonly FrozenDictionary<GatedContent, RegisteredManagedEvent> owners = configurations.All
        .SelectMany(managedEvent => Controlled(managedEvent).Select(content => KeyValuePair.Create(content, managedEvent)))
        .ToFrozenDictionary();

    public async ValueTask<bool> IsAvailableAsync(GatedContent content, DateTimeOffset at, CancellationToken ct) =>
        !owners.TryGetValue(content, out var owner)
        || await configurations.IsOpenAsync(owner, await configurations.ReadAsync(owner.Definition, ct), at, ct);

    private static IEnumerable<GatedContent> Controlled(RegisteredManagedEvent managedEvent) =>
        managedEvent.Definition.ControlledContent is not { } content ? [] :
        [
            ..content.Dungeons.Select(GatedContent.Dungeon),
            ..content.Quests.Select(GatedContent.Quest),
            ..content.Towns.Select(GatedContent.Town),
        ];
}
