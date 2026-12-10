using System.Text.Json;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Events;

internal sealed class HugePumpkinRuleService(HugePumpkinSeasonRules defaults, IItemPlacementRuleService items, ITownDefinitionSource towns)
{
    private const int MinimumLevel = 20;
    private const int Axe = 10006460;
    private const int Fragment = 10006464;
    private const int Candy = 10006461;
    internal const int FarmerNpcId = 20108;
    private const byte PlazaTown = 2;
    private const byte PlazaArea = 2;
    private const CharacterActivity TownMutationConflicts = CharacterActivity.TradeAccepted
        | CharacterActivity.PrivateStall | CharacterActivity.ExpertStoreOfSession;

    private static IReadOnlyList<int> BuffTiers { get; } = Array.AsReadOnly(new[] { 1093, 1094, 1095, 1096 });
    private static readonly TownNpcPlacement[] TownNpcs =
    [
        new(PlazaTown, PlazaArea, new(680, 210) { NpcId = FarmerNpcId }, FacesLeft: false),
        new(PlazaTown, PlazaArea, new(800, 210) { NpcId = 20109 }, FacesLeft: true),
    ];

    internal static HugePumpkinSeasonRules ReadDefaults(IConfiguration configuration)
    {
        int Setting(string key, int fallback) => configuration[$"HugePumpkin:{key}"] is not { } raw
            ? fallback : int.TryParse(raw, out var value) ? value : 0;

        return new(Setting("MaximumHp", 4), Setting("StageCandy", 1));
    }

    internal HugePumpkinSeasonRules? FrozenRules(EventConfiguration configuration) =>
        configuration.State?.Deserialize<HugePumpkinSeasonRules>();

    internal async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState, CancellationToken ct)
    {
        var rules = FrozenRules(configuration) ?? defaults;
        if (rules.MaximumHp is < 2 or > 100_000 || rules.StageCandy is < 1 or > 100)
            return new("南瓜最大 HP 需为 2 至 100000，阶段糖果数量需为 1 至 100。");
        if (!prepareState && !configuration.Enabled) return new(null);
        foreach (var id in new[] { Axe, Fragment, Candy })
        {
            if (await items.PlacementForAsync(id, ct) is not { WorldClass: ItemWorldClass.Interchangeable })
                return new($"南瓜活动道具 {id} 不可用。");
        }
        return new(null, prepareState ? JsonSerializer.SerializeToElement(rules) : null);
    }

    internal bool OwnsShop(int npcId) => npcId == FarmerNpcId;
    internal bool IsPlaza(byte townId, byte areaId) => townId == PlazaTown && areaId == PlazaArea;
    internal bool CanParticipate(int level) => level >= MinimumLevel;
    internal bool AllowsTownAction(HugePumpkinAction action, CharacterActivity activity) =>
        action == HugePumpkinAction.Status || (activity & TownMutationConflicts) == 0;

    internal ItemDeliveryGrant? AxeForClear(DungeonRunState run, int level) =>
        run is { Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary }, ClearOpen: true }
        && CanParticipate(level) && run.Layout.BasisLevel > 0 && Math.Abs(level - (int)run.Layout.BasisLevel) <= 5
            ? new(Axe, 1) : null;

    internal HugePumpkinExchange ExchangeFor(HugePumpkinAction action) => action == HugePumpkinAction.Hit
        ? new(Axe, new(Fragment, 1), HugePumpkinOutcome.NoAxe)
        : new(Fragment, new(Candy, 1), HugePumpkinOutcome.NoFragment);

    internal HugePumpkinHit ApplyHit(int hp, HugePumpkinSeasonRules rules)
    {
        var remaining = hp - 1;
        var candy = remaining == 0 ? 2 * rules.StageCandy : remaining == rules.MaximumHp / 2 ? rules.StageCandy : 0;
        return new(remaining, candy > 0 ? new(Candy, candy) : null);
    }

    internal HugePumpkinBuffState NoDailyBuff() => new(null, BuffTiers);

    internal HugePumpkinBuffState DailyBuff(int hp, HugePumpkinSeasonRules rules)
    {
        // A21 lights segments through the truncated fill index, inclusive. Every two segments share a color.
        // At exactly 25% the third segment is yellow, so award the third tier. Defeat keeps the highest tier.
        var last = BuffTiers.Count - 1;
        var bandFromLeft = Math.Min(hp * BuffTiers.Count / rules.MaximumHp, last);
        return new(BuffTiers[last - bandFromLeft], BuffTiers);
    }

    internal async ValueTask<IReadOnlyList<TownNpcPlacement>> DynamicPlacementsAsync(CancellationToken ct)
    {
        var town = await towns.GetAsync(PlazaTown, ct).ConfigureAwait(false);
        if (town?.AreaAt(PlazaArea) is not { } plaza) return [];

        // Underfoot's plaza has a single map script. GetNpcIdsAsync also follows map imports.
        var staticNpcs = await towns.GetNpcIdsAsync(plaza.MapPath, ct).ConfigureAwait(false);
        return TownNpcs.Where(npc => !staticNpcs.Contains(npc.Position.NpcId)).ToArray();
    }
}

internal sealed record HugePumpkinSeasonRules(int MaximumHp, int StageCandy);
internal readonly record struct HugePumpkinExchange(int CostItemId, ItemDeliveryGrant Reward, HugePumpkinOutcome MissingCost);
internal readonly record struct HugePumpkinHit(int RemainingHp, ItemDeliveryGrant? StageReward);
