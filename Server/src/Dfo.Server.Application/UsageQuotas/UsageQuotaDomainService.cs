using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Application.World;
using Dfo.Server.Application.World.BossTower;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Accounts;

namespace Dfo.Server.Application.UsageQuotas;

/// <summary>The sole quota mutation authority; domains retain eligibility, limits, and period interpretation.</summary>
internal sealed class UsageQuotaDomainService(IUsageQuotaStore store, IDomainTransactionAccessor transactions,
    IEventService events) : IUsageQuotaDomainService,
    IDomainEventSubscriber<GothicPartyEntryRecorded>,
    IDomainEventSubscriber<MoroLaboratoryEntryRecorded>, IDomainEventSubscriber<ReviveCoinClaimRecorded>, IDomainEventSubscriber<GiantDragonCrystalExchangeRecorded>, IDomainEventSubscriber<LostLandEntryRecorded>,
    IDomainEventSubscriber<RoundTableEntryRecorded>, IDomainEventSubscriber<RoundTableStageCleared>,
    IDomainEventSubscriber<AncientGateEquipmentAttemptRecorded>, IDomainEventSubscriber<BattleshipGraciaQuotaRecorded>, IDomainEventSubscriber<ConsumableUsageRecorded>, IDomainEventSubscriber<PremiumUsageRecorded>,
    IDomainEventSubscriber<MirrorEntryRecorded>, IDomainEventSubscriber<MirrorRewardRecorded>,
    IDomainEventSubscriber<TreasureCityQuotaRecorded>,
    IDomainEventSubscriber<ThreeKingdomsEntryRecorded>, IDomainEventSubscriber<ThreeKingdomsStageCleared>,
    IDomainEventSubscriber<GoldSilverHornEntryRecorded>, IDomainEventSubscriber<AltarEntryRecorded>, IDomainEventSubscriber<TournamentEntryRecorded>, IDomainEventSubscriber<DimensionEntryRecorded>, IDomainEventSubscriber<DimensionBonusRecorded>, IDomainEventSubscriber<DespairQuotaRecorded>, IDomainEventSubscriber<HerasQuotaRecorded>,
    IDomainEventSubscriber<DailyBossTowerProgressRecorded>, IDomainEventSubscriber<EpicRoadQuotaRecorded>
{
    public ValueTask<UsageQuotaValue?> ReadAccountAsync(AccountId account, UsageQuotaKey key, CancellationToken ct) =>
        store.ReadAccountAsync(account, key, ct);

    public ValueTask HandleAsync(DomainEventEnvelope<EpicRoadQuotaRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(default, UsageQuotaKey.EpicRoad(p.Counter, p.Period), p.Expected, new(p.Value, null), p.AccountId)], ct);
    }

    public ValueTask<UsageQuotaValue?> ReadAsync(CharacterId character, UsageQuotaKey key, CancellationToken ct) =>
        store.ReadAsync(character, key, ct);
    public ValueTask HandleAsync(DomainEventEnvelope<GiantDragonCrystalExchangeRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.GiantDragonCrystalExchange(p.Period), p.Expected, new(1, null))], ct);
    }
    public ValueTask HandleAsync(DomainEventEnvelope<MoroLaboratoryEntryRecorded> message, CancellationToken ct)
    {
        var entry = message.Payload;
        return ApplyAsync([new(entry.CharacterId, UsageQuotaKey.MoroLaboratory(entry.Period), entry.Expected, new(entry.Used, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<GothicPartyEntryRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.GothicParty(p.Period), p.Expected, new(p.Used, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<LostLandEntryRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.LostLand(p.Period), p.Expected, new(p.Used, null))], ct);
    }
    public ValueTask HandleAsync(DomainEventEnvelope<RoundTableEntryRecorded> message, CancellationToken ct)
    {
        var fact = message.Payload;
        return ApplyAsync([new(fact.CharacterId, UsageQuotaKey.RoundTable(fact.DungeonId, fact.Period),
            fact.Expected, new(fact.Used, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<RoundTableStageCleared> message, CancellationToken ct)
    {
        var fact = message.Payload;
        return ApplyAsync([new(fact.CharacterId, UsageQuotaKey.RoundTableClear(fact.DungeonId, fact.Period),
            null, new(1, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<BattleshipGraciaQuotaRecorded> message, CancellationToken ct)
    {
        if (message.Payload.Writes.Any(write => write.Key.Family != UsageQuotaFamily.BattleshipGracia))
            throw new InvalidDataException("Battleship quota event contains a different quota family.");
        return ApplyAsync(message.Payload.Writes, ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<AncientGateEquipmentAttemptRecorded> message, CancellationToken ct) =>
        ApplyAsync(message.Payload.Characters.Select(character => new UsageQuotaWrite(
            character, UsageQuotaKey.AncientGate(message.Payload.Day), null, new(1, null))).ToArray(), ct);

    public ValueTask HandleAsync(DomainEventEnvelope<ReviveCoinClaimRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.ReviveCoin(p.Period), p.Expected, new(1, null))], ct);
    }
    public async ValueTask<IReadOnlyDictionary<int, ConsumableUsageRow>> ReadConsumablesAsync(CharacterId character, CancellationToken ct) =>
        (await store.ReadConsumablesAsync(character, ct).ConfigureAwait(false))
            .ToDictionary(x => x.Key, x => new ConsumableUsageRow(x.Value.UsedCount, x.Value.LastUsedAt));
    public async ValueTask<MirrorDailyQuota> ReadMirrorAsync(CharacterId character, DateOnly day, CancellationToken ct)
    {
        var value = await store.ReadMirrorAsync(character, day, ct).ConfigureAwait(false);
        if (value.Entries < 0 || value.Clears < 0) throw new InvalidDataException("Invalid mirror quota count.");
        return value;
    }

    public ValueTask HandleAsync(DomainEventEnvelope<ConsumableUsageRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.Consumable(p.ItemId),
            p.Expected is null ? null : new(p.Expected.UsedCount, p.Expected.LastUsedAt),
            new(p.Value.UsedCount, p.Value.LastUsedAt))], ct);
    }
    public ValueTask HandleAsync(DomainEventEnvelope<PremiumUsageRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync(p.Updates.Select(x => new UsageQuotaWrite(p.CharacterId, UsageQuotaKey.Premium(x.Counter),
            x.Expected is null ? null : new(x.Expected.UsedCount, x.Expected.LastConsumedAt), new(x.UsedCount, x.At))).ToArray(), ct);
    }
    public ValueTask HandleAsync(DomainEventEnvelope<MirrorEntryRecorded> message, CancellationToken ct) =>
        ApplyAsync(message.Payload.Participants.Select(x => new UsageQuotaWrite(x.CharacterId,
            UsageQuotaKey.Mirror("entries", x.Day), new(x.ExpectedEntries, null), new(x.Entries, null), x.AccountId)).ToArray(), ct);
    public ValueTask HandleAsync(DomainEventEnvelope<MirrorRewardRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([
            new(p.CharacterId, UsageQuotaKey.Mirror("clears", p.Day), new(p.Expected.Clears, null), new(p.Value.Clears, null), p.AccountId),
            new(p.CharacterId, UsageQuotaKey.Mirror("daily-reward", p.Day), new(p.Expected.DailyRewardClaimed ? 1 : 0, null),
                new(p.Value.DailyRewardClaimed ? 1 : 0, null), p.AccountId)], ct);
    }
    public ValueTask HandleAsync(DomainEventEnvelope<DimensionEntryRecorded> message, CancellationToken ct) =>
        ApplyAsync(message.Payload.Participants.Select(x => new UsageQuotaWrite(x.CharacterId, UsageQuotaKey.Dimension(x.Period),
            x.Expected, new(x.Used, null))).ToArray(), ct);

    public ValueTask HandleAsync(DomainEventEnvelope<DimensionBonusRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.DimensionBonus(p.Period), p.Expected, new(p.Bonus, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<DespairQuotaRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.Despair(p.Counter, p.Period), p.Expected, new(p.Used, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<AltarEntryRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.Altar(p.DungeonId, p.Period), p.Expected, new(p.Used, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<TournamentEntryRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.Tournament(p.DungeonId, p.Period), p.Expected, new(p.Used, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<HerasQuotaRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.Heras(p.Counter, p.Period), p.Expected, new(p.Value, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<GoldSilverHornEntryRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.GoldSilverHorn(p.Period), p.Expected, new(p.Used, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<ThreeKingdomsEntryRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, p.Key, p.Expected, new(p.Used, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<ThreeKingdomsStageCleared> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.ThreeKingdomsClear(p.DungeonId, p.Day), null, new(1, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<DailyBossTowerProgressRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        return ApplyAsync([new(p.CharacterId, UsageQuotaKey.DailyBossTower(p.Counter, p.Day), p.Expected, new(p.Count, null))], ct);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<TreasureCityQuotaRecorded> message, CancellationToken ct)
    {
        var p = message.Payload;
        if (p.Key.Family != UsageQuotaFamily.TreasureCity)
            throw new InvalidDataException("Not a Treasure City quota.");
        return ApplyAsync([new(p.CharacterId, p.Key, p.Expected, new(p.Used, null))], ct);
    }

    /// <summary>The stored shape each family allows: its reset day, counter names and value form.</summary>
    /// <remarks>The altar and tournament names are their dungeon ids in the legacy counter table.</remarks>
    private static bool Accepts(UsageQuotaKey key, UsageQuotaValue value) => key.Family switch
    {
        UsageQuotaFamily.Consumable => key.Day is null && value.LastUsedAt is not null,
        UsageQuotaFamily.Premium => key.Day is null && value.LastUsedAt is not null && value.UsedCount <= byte.MaxValue,
        UsageQuotaFamily.GiantDragonCrystalExchange => key.Day is null && value.UsedCount == 1 && value.LastUsedAt is null
            && long.TryParse(key.Name, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out _),
        UsageQuotaFamily.MoroLaboratory => Daily(key, value) && key.Name == "entries",
        UsageQuotaFamily.RoundTable => Daily(key, value) && value.UsedCount == 1,
        UsageQuotaFamily.BattleshipGracia => BattleshipGraciaRuleService.AcceptsQuota(key, value),
        UsageQuotaFamily.AncientGate => Daily(key, value) && key.Name == "equipment-attempt" && value.UsedCount == 1,
        UsageQuotaFamily.DailyBossTower => DailyBossTowerRuleService.AcceptsQuota(key, value),
        UsageQuotaFamily.ReviveCoin => Daily(key, value) && key.Name == "claim" && value.UsedCount == 1,
        UsageQuotaFamily.LostLand or UsageQuotaFamily.GoldSilverHorn or UsageQuotaFamily.GothicParty =>
            Daily(key, value) && key.Name == "entries",
        UsageQuotaFamily.EpicRoad => Daily(key, value) && key.Name is "entries" or "bonus" && value.UsedCount <= byte.MaxValue,
        UsageQuotaFamily.TreasureCity => Daily(key, value) && key.Name is "entries" or "recommended-clears",
        UsageQuotaFamily.DimensionDungeon or UsageQuotaFamily.HerasDungeon => Daily(key, value) && key.Name is "entries" or "bonus",
        UsageQuotaFamily.DespairTower => Daily(key, value) && key.Name is "entries" or "clears",
        UsageQuotaFamily.TournamentDungeon => Daily(key, value) && key.Name is "120" or "121" or "122",
        UsageQuotaFamily.ThreeKingdoms => Daily(key, value) && (key.Name is "4115" or "4116" or "4117" or "4118"
            || value.UsedCount == 1 && key.Name is "clear.4115" or "clear.4116" or "clear.4117" or "clear.4118"),
        UsageQuotaFamily.AltarDungeon => Daily(key, value) && key.Name is "11006" or "11007",
        UsageQuotaFamily.MirrorDungeon => Daily(key, value) && key.Name is "entries" or "clears" or "daily-reward"
            && (key.Name != "daily-reward" || value.UsedCount <= 1),
    };
    private static bool Daily(UsageQuotaKey key, UsageQuotaValue value) => key.Day is not null && value.LastUsedAt is null;

    private async ValueTask ApplyAsync(IReadOnlyList<UsageQuotaWrite> writes, CancellationToken ct)
    {
        if (transactions.Current is not { IsReadOnly: false })
            throw new InvalidOperationException("Quota mutations require the current writable business transaction.");
        ct.ThrowIfCancellationRequested();
        var identities = new HashSet<(CharacterId, UsageQuotaKey)>();
        // Validate the entire decided batch before any write. Failed CAS remains an exception
        // so an already-written sibling and the business inventory both roll back together.
        foreach (var write in writes)
        {
            if (!identities.Add((write.CharacterId, write.Key)) || write.Value.UsedCount < 0
                || write.Expected?.UsedCount < 0 || string.IsNullOrWhiteSpace(write.Key.Name)
                || !Enum.IsDefined(write.Key.Family) || !Accepts(write.Key, write.Value))
                throw new InvalidDataException("Invalid or duplicate quota change.");
            var current = write.Key.Family == UsageQuotaFamily.EpicRoad
                ? await store.ReadAccountAsync(write.Owner ?? throw new InvalidDataException("Epic Road quota needs its account."), write.Key, ct).ConfigureAwait(false)
                : await store.ReadAsync(write.CharacterId, write.Key, ct).ConfigureAwait(false);
            if (current != write.Expected)
                throw new InvalidOperationException("Quota changed since the business decision.");
        }
        foreach (var write in writes)
            if (!await store.CompareExchangeAsync(write, ct).ConfigureAwait(false))
                throw new InvalidOperationException("Quota changed during settlement.");
        foreach (var identity in writes.Where(x => x.Key.Family is not (UsageQuotaFamily.AncientGate or UsageQuotaFamily.DailyBossTower or UsageQuotaFamily.EpicRoad or UsageQuotaFamily.TreasureCity))
            .Select(x => (x.CharacterId, x.Key.Family)).Distinct())
            _ = await events.EnqueueAsync(new UsageQuotaChanged(identity.CharacterId, identity.Family), ct).ConfigureAwait(false);
    }
}
