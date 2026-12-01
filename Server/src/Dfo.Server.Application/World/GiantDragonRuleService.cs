using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class GiantDragonRuleService(IDungeonDefinitionSource dungeons, ITownDefinitionSource towns,
    GiantDragonOptions options, IItemCatalogSource items) : IGiantDragonRuleService
{
    public bool Supports(int id) => id is >= 3200 and <= 3202 or >= 3536 and <= 3540;
    public bool IsOpen(int id) => Supports(id) && options.Enabled && (id < 3536 || options.RestoredVariantsEnabled);

    public async ValueTask<GiantDragonEntryRule> EntryAsync(int id, CancellationToken ct)
    {
        if (!Supports(id)) throw new ArgumentOutOfRangeException(nameof(id));
        var definition = await dungeons.GetAsync(id, ct).ConfigureAwait(false);
        var restored = id >= 3536;
        var townId = restored ? 100 : 18;
        var areaId = restored ? 2 : 0;
        var gate = (await towns.GetAsync(townId, ct).ConfigureAwait(false))?.AreaAt(areaId);
        if (definition is null || definition.EntryMode != DungeonEntryMode.Maze
            || definition.PartyLimit != (id == 3540 ? 1 : 3) || !definition.ProhibitsPractice
            || gate is not { Kind: TownAreaKind.DungeonGate } || gate.Operand1 != (restored ? 98 : 30))
            throw new InvalidDataException("Giant dragon dungeon or native entrance is missing/incompatible.");
        // Local restoration policy: 3538 must remain accessible while 20728 is active,
        // because completing that quest itself requires clearing 3538. WDM pairs alone
        // do not prove the client's historical quest-gate algorithm.
        int? quest = id switch { 3536 => 20720, 3537 => 20722, 3538 or 3539 => 20728, 3540 => 20727, _ => null };
        var questRequirement = id switch
        {
            3540 => GiantDragonQuestRequirement.Active,
            3538 => GiantDragonQuestRequirement.ActiveOrCleared,
            >= 3536 => GiantDragonQuestRequirement.Cleared,
            _ => GiantDragonQuestRequirement.None,
        };
        GiantDragonTimeRewardPlan? reward = null;
        if (!restored)
        {
            var material = await items.FindAsync(10094602, ct).ConfigureAwait(false);
            if (material is not { ItemId: 10094602, Category: "material", EquipmentType: null }
                || !Enum.IsDefined((DropRarity)(material.Rarity ?? 0)))
                throw new InvalidDataException("Giant dragon unrefined crystal is missing/incompatible.");
            // Native time attack rewards unrefined crystals, not the independently rolled breath.
            // The blue gauge starts after 100 seconds; full 45-second steps are the local integer policy.
            // See Document/tasks/giant-dragon/TimeAttackReward.md.
            reward = new(new(10094602, 1, (DropRarity)(material.Rarity ?? 0), DropItemKind.Stackable),
                9, 2, TimeSpan.FromSeconds(145), TimeSpan.FromSeconds(45));
        }
        return new(definition, townId, areaId, quest, questRequirement)
        {
            TimeReward = reward,
            // This restored quest-only selector must resolve the quest maze rather than an ordinary maze.
            IntentOverride = id == 3540 ? DungeonEntryIntent.Directed(id) : null,
        };
    }

    public bool IsCardActive(int dungeonId, int cardId) => (dungeonId, cardId) switch
    {
        (3200, 110 or 111) or (3201, 112 or 113) or (3202, 114 or 115) => true,
        _ => false,
    };

    public IReadOnlyList<RolledDrop> ResolveBossReward(GiantDragonTimeRewardPlan plan, int dungeonId,
        IEnumerable<GiantDragonEntryCard> cardsAtEntry, TimeSpan elapsed, IReadOnlyList<RolledDrop> pending)
    {
        var count = GiantDragonTimeRewardRules.CountFor(plan, elapsed);
        var bonus = dungeonId is 3200 or 3201 ? DropBonus(cardsAtEntry) : 0;
        var drops = pending.Where(drop => drop.ItemId != plan.Material.ItemId || !SharedGround(drop));
        if (dungeonId == 3200)
            count += count * bonus / 100;
        else if (dungeonId == 3201 && bonus > 0)
            drops = drops.Select(drop => drop.ItemId == 3326 && SharedGround(drop)
                ? drop with { Count = checked(drop.Count * (100 + bonus) / 100) } : drop);
        return drops.Concat(Enumerable.Repeat(plan.Material with { Count = 1 }, count)).ToArray();
    }

    public int ResolveOrbDropBonus(int dungeonId, int monsterId, IEnumerable<GiantDragonEntryCard> cardsAtEntry) =>
        dungeonId == 3202 && monsterId == 69761 ? DropBonus(cardsAtEntry) : 0;

    public int? DrawClearCard(int dungeonId, IReadOnlyList<GiantDragonCard> cards, Func<int, int> next)
    {
        if (dungeonId is < 3200 or > 3202 || cards.Count == 0) return null;
        var roll = next(cards.Sum(card => card.Weight));
        foreach (var card in cards)
        {
            roll -= card.Weight;
            if (roll < 0) return card.Id;
        }
        return null;
    }

    private static bool SharedGround(RolledDrop drop) =>
        drop.OwnerCharacterId is null && drop.Delivery == RolledDropDelivery.Ground;

    private static int DropBonus(IEnumerable<GiantDragonEntryCard> cardsAtEntry) =>
        cardsAtEntry.Where(card => card.IsActive).Select(card => card.Id switch
        {
            110 => 50,
            111 or 112 or 114 => 100,
            113 or 115 => 200,
            _ => 0,
        }).DefaultIfEmpty().Max();
}

internal static class GiantDragonTimeRewardRules
{
    internal static int CountFor(GiantDragonTimeRewardPlan plan, TimeSpan elapsed)
    {
        var lost = elapsed < plan.FirstDecreaseAt ? 0
            : 1 + (elapsed.Ticks - plan.FirstDecreaseAt.Ticks) / plan.StepPeriod.Ticks;
        return (int)Math.Max(plan.MinimumCount, plan.MaximumCount - lost);
    }
}
