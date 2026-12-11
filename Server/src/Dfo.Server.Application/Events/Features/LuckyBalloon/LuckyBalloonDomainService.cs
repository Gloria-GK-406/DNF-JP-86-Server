using System.Numerics;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyBalloonDomainService(IEventPersistence events, ManagedEventConfigurationDomainService configurations,
    ILuckyBalloonPersistence progress, LuckyBalloonRuleService rules,
    IItemDeliveryDomainService delivery, ITownAreaDomainService town,
    ICharacterActivityAdmission admission, TimeProvider clock, ICharacterDomainService characters,
    IEntryPlacementRuleService placement, IPackageOpeningRuleService packageRules,
    IOpeningInventoryDomainService opening, ICharacterBusinessInventoryDomainService inventory,
    IInventoryEffectPreflightDomainService inventoryPreflight)
    : ILuckyBalloonDomainService
{
    public async ValueTask<RolledDrop?> DrawBoxAsync(MonsterDropContext context, CancellationToken ct)
    {
        if (!rules.CanDrawBox(context) || await ActiveAsync(clock.GetUtcNow(), ct).ConfigureAwait(false) is not { } active
            || rules.RollBox(context, active) is not { } drop)
            return null;
        var leader = await characters.Get(context.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
        return leader is not null && await rules.IsRecommendedAsync(context.DungeonId, leader.Level, ct).ConfigureAwait(false)
            ? drop : null;
    }

    public async ValueTask<ItemUseApplication?> OpenCarriedBoxAsync(SelectedSessionIdentity player,
        IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        var boxes = await inventory.FindCarriedItemsAsync(player.CharacterId, rules.BoxItemId, ct).ConfigureAwait(false);
        var item = rules.SelectCarriedBox(boxes, clock.GetUtcNow());
        return item?.BusinessSlot is { } slot
            ? await TryOpenBoxAsync(player, slot, item, footprint, ct).ConfigureAwait(false)
            : null;
    }

    public async ValueTask<ItemUseApplication?> TryOpenBoxAsync(SelectedSessionIdentity player, BusinessSlot slot,
        ItemReference item, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        if (!rules.OwnsBox(item.ItemId)) return null;
        var at = clock.GetUtcNow();
        if (!rules.IsUsableBox(item, at))
            return new(ItemUsability.NotAUsableItem, item.ItemId, item.Count);
        if (town.Find(player.CharacterId)?.Session != player || admission.Conflict(ActivityAdmission.TownItemAction, player) is not null
            || await ActiveAsync(at, ct).ConfigureAwait(false) is not { } active)
            return new(ItemUsability.PlaceNotAllowed, item.ItemId, item.Count);
        var current = await ProgressAsync(player.AccountId, active.SeasonId, at, ct).ConfigureAwait(false);
        if (!rules.CanOpenBox(current, active))
            return new(ItemUsability.OnCooldown, item.ItemId, item.Count);
        var dart = (await packageRules.PrepareAsync([rules.DrawDart(Random.Shared.Next())], at, ct).ConfigureAwait(false)).Single();
        DomainEffect[] plan = [new ConsumeFromContainerEffect(slot, item.ItemId, 1),
            new GrantPreparedItemEffect(dart, ItemDeliveryMode.InventoryOnly)];
        var preview = await inventoryPreflight.PreviewAsync(new(player.AccountId, player.CharacterId, at, footprint, player),
            plan, ct).ConfigureAwait(false);
        if (preview.Rejection != InventoryEffectRejection.None)
            return new(ItemUsability.PlaceNotAllowed, item.ItemId, item.Count);
        var settled = await opening.ApplyAsync(player, plan, at, footprint, ct).ConfigureAwait(false);
        var debit = settled.Applied.Changes<ContainerConsumptionChange>().Single();
        current = current with { BoxesOpened = current.BoxesOpened + 1 };
        await progress.SaveAsync(player.AccountId, active.SeasonId, current, ct).ConfigureAwait(false);
        var darts = await CarriedDartsAsync(player, at, ct).ConfigureAwait(false);
        return new(ItemUsability.Allowed, item.ItemId, debit.RemainingCount, settled.Applied)
        {
            OpeningReceipt = settled.Inventory,
            Outcome = new LuckyBalloonBoxOpened(rules.Snapshot(player.AccountId, active, current, rules.DartBalances(current, darts))),
        };
    }

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity player, int npcId, DateTimeOffset at, CancellationToken ct)
    {
        if (!rules.OwnsShop(npcId)) return true;
        return town.Find(player.CharacterId) is { } member && member.Session == player
            && await placement.IsSeriaRoomAsync(member.Area.TownId, member.Area.AreaId, ct).ConfigureAwait(false)
            && await ActiveAsync(at, ct).ConfigureAwait(false) is not null;
    }

    public async ValueTask<LuckyBalloonState?> StateAsync(SelectedSessionIdentity player, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (configuration is null) return null;
        var current = await ProgressAsync(player.AccountId, configuration.SeasonId, at, ct).ConfigureAwait(false);
        var darts = await CarriedDartsAsync(player, at, ct).ConfigureAwait(false);
        return rules.Snapshot(player.AccountId, configuration, current, rules.DartBalances(current, darts));
    }

    public async ValueTask<bool> RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (configuration is null || run == Guid.Empty
            || !await rules.IsRecommendedAsync(dungeonId, level, ct).ConfigureAwait(false))
            return false;

        var current = await ProgressAsync(account, configuration.SeasonId, at, ct).ConfigureAwait(false);
        if (!rules.CanRecordClear(current, configuration)) return false;
        if (!await events.TryRecordConsumedRunAsync(LuckyBalloonEvent.Definition.EventId, configuration.SeasonId, account, run, ct)
            .ConfigureAwait(false)) return false;
        await progress.SaveAsync(account, configuration.SeasonId, current with
        {
            WeeklyClears = current.WeeklyClears + 1,
        }, ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<LuckyBalloonResult> PlayAsync(SelectedSessionIdentity player, LuckyBalloonAction action,
        DateTimeOffset at, IEffectFootprintRecorder? footprint, CancellationToken ct)
    {
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (configuration is null) return new(LuckyBalloonOutcome.Closed);
        if (town.Find(player.CharacterId)?.Session != player || admission.Conflict(ActivityAdmission.TownItemAction, player) is not null)
            return new(LuckyBalloonOutcome.NotInTown);

        var season = configuration.SeasonId;
        var account = player.AccountId;
        var current = await ProgressAsync(account, season, at, ct).ConfigureAwait(false);
        var carried = await CarriedDartsAsync(player, at, ct).ConfigureAwait(false);
        var balances = rules.DartBalances(current, carried);
        var board = new LuckyBalloonBoard(account, season, current.Week, current.Resets);
        var state = rules.Snapshot(account, configuration, current, balances, board);
        if (action.Kind == LuckyBalloonActionKind.Status) return new(LuckyBalloonOutcome.Status, state);
        if (action.Kind == LuckyBalloonActionKind.Reset)
        {
            if (!rules.CanReset(current, state))
                return new(LuckyBalloonOutcome.ResetUnavailable, state);
            current = current with { Resets = current.Resets + 1, Popped = 0 };
            await progress.SaveAsync(account, season, current, ct).ConfigureAwait(false);
            return new(LuckyBalloonOutcome.Reset, rules.Snapshot(account, configuration, current, balances));
        }

        var color = action.Color;
        if (action.Kind != LuckyBalloonActionKind.Throw || !rules.IsDartColor(color))
            return new(LuckyBalloonOutcome.Invalid, state);
        if (balances[color] == 0) return new(LuckyBalloonOutcome.NoDart, state);
        var hits = board.Throw(current.Popped, color, Random.Shared.Next());
        if (hits == 0) return new(LuckyBalloonOutcome.NoTarget, state);

        var popped = current.Popped | hits;
        var completed = board.CompletedColors(popped) - board.CompletedColors(current.Popped);
        OpeningInventoryReceipt? receipt = null;
        if (carried[color].FirstOrDefault() is { BusinessSlot: { } dartSlot } dart)
        {
            var settled = await opening.ApplyAsync(player, [new ConsumeFromContainerEffect(dartSlot, dart.ItemId, 1)], at,
                footprint ?? throw new InvalidOperationException("Throwing a carried dart requires an effect footprint."), ct).ConfigureAwait(false);
            receipt = settled.Inventory;
        }
        else
        {
            // Balances earned before inventory settlement remain usable until the daily reset.
            current = current with { Darts = current.Darts.SetItem(color, current.Darts[color] - 1) };
        }
        current = current with { Popped = popped };
        await progress.SaveAsync(account, season, current, ct).ConfigureAwait(false);
        if (completed > 0)
            await delivery.GrantByMailAsync(account, player.CharacterId,
                [rules.ColorReward(completed, configuration)],
                configuration.Title, ct).ConfigureAwait(false);
        return new(LuckyBalloonOutcome.Hit, rules.Snapshot(account, configuration, current,
            balances.SetItem(color, balances[color] - 1), board), BitOperations.PopCount(hits), completed, receipt);
    }

    private async ValueTask<EventConfiguration?> ActiveAsync(DateTimeOffset at, CancellationToken ct)
    {
        var definition = LuckyBalloonEvent.Definition;
        var configuration = await configurations.ReadAsync(definition, ct).ConfigureAwait(false);
        var registered = configurations.Find(definition.EventId) ?? throw new InvalidOperationException("Lucky balloon is not registered.");
        return await configurations.IsOpenAsync(registered, configuration, at, ct).ConfigureAwait(false) ? configuration : null;
    }

    private async ValueTask<LuckyBalloonProgress> ProgressAsync(AccountId account, string season, DateTimeOffset at, CancellationToken ct) =>
        rules.CurrentProgress(await progress.ReadAsync(account, season, ct).ConfigureAwait(false), at);

    private async ValueTask<ItemReference[][]> CarriedDartsAsync(SelectedSessionIdentity player, DateTimeOffset at, CancellationToken ct)
    {
        var materialBag = inventory.GetStore(player.CharacterId, BusinessInventoryStoreKind.Item)
            .FindContainer(BusinessInventorySpace.Material);
        var items = materialBag is null ? [] : await materialBag.GetAllAsync(ct).ConfigureAwait(false);
        return rules.GroupCarriedDarts(items, at);
    }
}
