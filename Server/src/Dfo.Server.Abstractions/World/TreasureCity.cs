using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Abstractions.World;

public sealed record TreasureCityMerchant(int NpcId, int ShopId, int CatalogNpcId);

public sealed record TreasureCityDefinition(DungeonDefinition Dungeon, ImmutableHashSet<int> GateAreas,
    ImmutableDictionary<int, TreasureCityMerchant> Merchants, ItemDeliveryGrant ClearReward);

public interface ITreasureCityContentSource
{
    ValueTask<TreasureCityDefinition?> ReadAsync(int dungeonId, int townId, int worldMapId, CancellationToken ct);
}

public interface ITreasureCityDomainService : IDungeonBossClearHook
{
    bool Supports(int dungeonId);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
    ValueTask RecordRecommendedClearAsync(DungeonRunState run, DungeonClearParticipant player,
        int level, DateTimeOffset clearedAt, CancellationToken ct);
}

public sealed record TreasureCityInventoryChanged(CharacterId CharacterId, ImmutableArray<BusinessSlot> Slots) : IDomainEvent;
