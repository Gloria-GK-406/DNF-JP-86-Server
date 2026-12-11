using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class JewelryBattleRuleService(JewelryBattleOptions options, IItemPlacementRuleService items,
    IMaterialConsumptionRuleService materials, IDungeonDefinitionSource dungeons, ITownDefinitionSource towns)
    : IOnlineRefilledTicketRule
{
    internal const int NpcId = 20208;

    internal static TownNpcPlacement Entrance { get; } = new(2, 0, new(330, 339) { NpcId = NpcId }, FacesLeft: false);

    // Cashy stands in Seria's room; a content layout that makes that area something else has no place for her.
    internal async ValueTask<bool> CanPlaceEntranceAsync(CancellationToken ct) =>
        (await towns.GetAsync(Entrance.TownId, ct).ConfigureAwait(false))?.AreaAt(Entrance.AreaId) is { Kind: TownAreaKind.Gate };
    private const int Ticket = 490003590;
    private const int Coin = 490003582;
    private const int DailyLimit = 5;
    private static readonly TimeSpan Countdown = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ReportWindow = TimeSpan.FromSeconds(100);
    private static readonly int[] CoinThresholds = [1, 30, 60, 90, 120];
    private static readonly Dictionary<int, int> Milestones = new()
    {
        [5] = 490003583, [25] = 490003584, [50] = 490003585,
        [75] = 490003586, [100] = 490003587, [120] = 490003588,
    };

    public int TicketItemId => Ticket;
    internal bool SendsDailyTicket => options.DailyTicketMail;
    internal bool OwnsShop(int npcId) => npcId == NpcId;
    internal IReadOnlyCollection<int> FragmentItemIds { get; } = [JewelryBattleView.FragmentItemId];
    internal bool IsFragment(int itemId) => FragmentItemIds.Contains(itemId);
    internal bool SupportsDifficulty(uint difficulty) => difficulty <= 2;
    internal bool AllowsPlayAt(ItemUsePlace? place) => place == ItemUsePlace.SeriaRoom;
    internal bool SupportsReport(uint finish) => finish <= 1;
    internal bool IsProgressReport(uint finish) => finish == 0;
    internal ItemDeliveryGrant DailyTicket() => new(Ticket, 1);
    internal ItemDeliveryOptions MailOptions(string key, DateTimeOffset now) =>
        new(null, key) { MailExpiresAt = now.AddDays(15) };

    internal async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(CancellationToken ct)
    {
        try
        {
            if (!await CanCarryAsync(Ticket, ct).ConfigureAwait(false))
                return new("PVF 缺少可携带的宝石争夺战悬赏令。");
            if (options.FragmentDropPercent > 0 && !await CanCarryAsync(JewelryBattleView.FragmentItemId, ct).ConfigureAwait(false))
                return new("PVF 缺少可携带的悬赏令碎片。");
            if (options.RewardsEnabled)
                foreach (var id in Milestones.Values.Prepend(Coin))
                    if (!await CanCarryAsync(id, ct).ConfigureAwait(false))
                        return new("PVF 缺少可发放的宝石争夺战奖励。");
            return new(null);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new(error.Message);
        }
    }

    internal JewelryBattleStartStatus CheckAdmission(JewelryBattleProgress state, DateOnly day, DateTimeOffset now,
        bool activeSessionInWorld)
    {
        if (state.Run is { } active && now - active.StartedAt <= ReportWindow && activeSessionInWorld)
            return JewelryBattleStartStatus.Unavailable;
        return Used(state, day) >= DailyLimit ? JewelryBattleStartStatus.DailyLimit : JewelryBattleStartStatus.Started;
    }

    internal MaterialCost? AdmissionCost(IReadOnlyList<ItemReference>? held, DateTimeOffset now)
    {
        var ticket = held?.FirstOrDefault(item => item.BusinessSlot is not null
            && !item.Snapshot.Lifetime.IsExpired(now) && materials.IsConsumable(item, Ticket));
        return ticket?.BusinessSlot is { } slot ? new(slot, Ticket, 1) : null;
    }

    internal JewelryBattleProgress Admit(JewelryBattleProgress state, DateOnly day, JewelryBattleRun run) =>
        state with { AdmissionDay = day, UsedToday = Used(state, day) + 1, Run = run };

    // A21 computes the score locally. The report limits only bound the server payout.
    internal bool AcceptScore(JewelryBattleRun run, DateTimeOffset now, uint finish, uint partial, uint total)
    {
        var elapsed = now - run.StartedAt;
        return elapsed >= (IsProgressReport(finish) ? TimeSpan.Zero : Countdown) && elapsed <= ReportWindow
            && total >= run.Score && partial <= total && total <= Math.Min(300, 8 + 4 * Math.Floor(elapsed.TotalSeconds));
    }

    internal JewelryBattleView View(JewelryBattleProgress state, DateOnly day) => new(state.Completed, Used(state, day));

    internal (JewelryBattleProgress Progress, IReadOnlyList<ItemDeliveryGrant> Awards, int Coins) Settle(JewelryBattleProgress state,
        uint score)
    {
        var next = state with { Run = null, Completed = checked(state.Completed + 1) };
        if (!options.RewardsEnabled) return (next, [], 0);

        var coins = CoinThresholds.Count(threshold => score >= threshold);
        var awards = new List<ItemDeliveryGrant>(2);
        if (coins > 0) awards.Add(new(Coin, coins));
        if (Milestones.TryGetValue(next.Completed, out var milestone)) awards.Add(new(milestone, 1));
        return (next, awards, coins);
    }

    internal bool CanDropFragment(MonsterDropContext context) =>
        options.FragmentDropPercent != 0 && context.RandomDropCount != 0 && context.MonsterRank is >= 0 and <= 3;

    internal async ValueTask<IReadOnlyList<RolledDrop>> DrawFragmentsAsync(MonsterDropContext context, int level, CancellationToken ct)
    {
        if (await dungeons.GetAsync(context.DungeonId, ct).ConfigureAwait(false) is not { } dungeon
            || !DungeonRecommendation.IsRecommended(dungeon, level))
            return [];

        const ulong fragmentSeed = 0x4A45_5745_4C46_5247UL;
        var seed = DropRandom.SeedFor(context.Seed, context.MapId, context.Cell.X, context.Cell.Y, context.ActorSequence)
            ^ fragmentSeed;
        var drops = new List<RolledDrop>();
        for (var round = 0; round < context.DrawMultipliers.For(DropDrawEntry.World); round++)
        {
            var random = new DropRandom(DropRandom.ForRound(seed, new(DropDrawEntry.World, round)));
            if (random.Hits(options.FragmentDropPercent, 100))
                drops.Add(new(JewelryBattleView.FragmentItemId, 1, DropRarity.Rare, DropItemKind.Stackable));
        }
        return drops;
    }

    private async ValueTask<bool> CanCarryAsync(int id, CancellationToken ct) =>
        await items.PlacementForAsync(id, ct).ConfigureAwait(false) is { WorldClass: ItemWorldClass.Interchangeable } item
        && item.Destination.Space.IsCarriedItemSpace();

    private static int Used(JewelryBattleProgress state, DateOnly day) => state.AdmissionDay == day ? state.UsedToday : 0;
}
