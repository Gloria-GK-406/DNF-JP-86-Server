using System.Collections.Frozen;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Inventory;

/// <summary>A feature that owns what using one of its items from the inventory does.</summary>
/// <remarks>
/// The item use path asks the owner of the item before any built-in use, so an owned item never reaches the
/// generic rules. Anything the owner settled beyond the receipt travels as its own <see cref="ItemUseOutcome"/>.
/// </remarks>
internal interface IStackableUseParticipant
{
    IReadOnlyCollection<int> ItemIds { get; }

    ValueTask<ItemUseApplication> UseAsync(SelectedSessionIdentity session, BusinessSlot source, ItemReference item,
        IEffectFootprintRecorder footprint, CancellationToken ct);
}

/// <summary>The item-keyed table of <see cref="IStackableUseParticipant"/>; each item has at most one owner.</summary>
internal sealed class StackableUseParticipants
{
    private readonly FrozenDictionary<int, IStackableUseParticipant> owners;

    public StackableUseParticipants(IEnumerable<IStackableUseParticipant> participants)
    {
        var table = new Dictionary<int, IStackableUseParticipant>();
        foreach (var participant in participants)
            foreach (var itemId in participant.ItemIds)
                if (!table.TryAdd(itemId, participant))
                    throw new InvalidOperationException(
                        $"Item {itemId} is used by both {table[itemId].GetType().Name} and {participant.GetType().Name}.");
        owners = table.ToFrozenDictionary();
    }

    public IStackableUseParticipant? OwnerOf(int itemId) => owners.GetValueOrDefault(itemId);
}

internal static class StackableUseRegistration
{
    internal static IServiceCollection AddStackableUseParticipant<TParticipant>(this IServiceCollection services)
        where TParticipant : class, IStackableUseParticipant
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IStackableUseParticipant, TParticipant>());
        return services;
    }
}
