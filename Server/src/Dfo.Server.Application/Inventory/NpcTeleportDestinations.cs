using System.Collections.Frozen;
using Dfo.Server.Data.Characters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Inventory;

/// <summary>Where an NPC teleport potion that names this NPC lands, while the NPC stands in town.</summary>
/// <remarks>
/// The potion's content names the NPC; whoever places that NPC answers for it. Null refuses the potion, for example
/// while the NPC is not placed.
/// </remarks>
internal interface INpcTeleportDestination
{
    int NpcId { get; }

    ValueTask<CharacterPositionState?> DestinationAsync(int itemId, byte townId, DateTimeOffset at, CancellationToken ct);
}

/// <summary>The NPC-keyed table of <see cref="INpcTeleportDestination"/>; each NPC has at most one owner.</summary>
internal sealed class NpcTeleportDestinations
{
    private readonly FrozenDictionary<int, INpcTeleportDestination> owners;

    public NpcTeleportDestinations(IEnumerable<INpcTeleportDestination> destinations)
    {
        var table = new Dictionary<int, INpcTeleportDestination>();
        foreach (var destination in destinations)
            if (!table.TryAdd(destination.NpcId, destination))
                throw new InvalidOperationException(
                    $"NPC {destination.NpcId} is a teleport destination of both {table[destination.NpcId].GetType().Name} and {destination.GetType().Name}.");
        owners = table.ToFrozenDictionary();
    }

    /// <summary>The landing for a potion naming <paramref name="npcId"/>; null when nobody owns that NPC or its owner refuses.</summary>
    public ValueTask<CharacterPositionState?> DestinationAsync(int npcId, int itemId, byte townId, DateTimeOffset at,
        CancellationToken ct) =>
        owners.TryGetValue(npcId, out var owner)
            ? owner.DestinationAsync(itemId, townId, at, ct)
            : ValueTask.FromResult<CharacterPositionState?>(null);
}

internal static class NpcTeleportDestinationRegistration
{
    internal static IServiceCollection AddNpcTeleportDestination<TDestination>(this IServiceCollection services)
        where TDestination : class, INpcTeleportDestination
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<INpcTeleportDestination, TDestination>());
        return services;
    }
}
