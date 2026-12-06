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
    IApplyEffectsDomainService effects, IEntryPlacementRuleService placement)
    : ILuckyBalloonDomainService
{
    private const int WeeklyResetLimit = LuckyBalloonEvent.WeeklyResetLimit;

    public async ValueTask<RolledDrop?> DrawBoxAsync(MonsterDropContext context, CancellationToken ct)
    {
        if (!context.AllowsLuckyBalloonBoxes || context.RandomDropCount == 0 || context.MonsterRank is < 0 or > 3
            || await ActiveAsync(clock.GetUtcNow(), ct).ConfigureAwait(false) is not { } active)
            return null;
        var parameters = LuckyBalloonParameters.Parse(active.Parameters);
        var percent = context.MonsterRank switch
        {
            3 => parameters.BossBoxPercent,
            1 or 2 => parameters.EliteBoxPercent,
            _ => parameters.MonsterBoxPercent,
        };
        var random = new DropRandom(DropRandom.SeedFor(context.Seed, context.MapId, context.Cell.X, context.Cell.Y,
            context.ActorSequence) ^ 0x4241_4C4C_4F4F_4E38UL);
        if (random.Next(100) > percent) return null;
        var leader = await characters.Get(context.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
        return leader is not null && await rules.IsRecommendedAsync(context.DungeonId, leader.Level, ct).ConfigureAwait(false)
            ? new RolledDrop(LuckyBalloonEvent.BoxItemId, 1, DropRarity.Uncommon, DropItemKind.Stackable) : null;
    }

    public async ValueTask<ItemUseApplication?> TryOpenBoxAsync(SelectedSessionIdentity player, BusinessSlot slot,
        ItemReference item, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        if (item.ItemId != LuckyBalloonEvent.BoxItemId) return null;
        var at = clock.GetUtcNow();
        if (!item.IsPile || item.Count < 1 || item.Snapshot.Lifetime.IsExpired(at))
            return new(ItemUsability.NotAUsableItem, item.ItemId, item.Count);
        if (town.Find(player.CharacterId)?.Session != player || admission.Conflict(ActivityAdmission.TownItemAction, player) is not null
            || await ActiveAsync(at, ct).ConfigureAwait(false) is not { } active)
            return new(ItemUsability.PlaceNotAllowed, item.ItemId, item.Count);
        var parameters = LuckyBalloonParameters.Parse(active.Parameters);
        var current = await ProgressAsync(player.AccountId, active.SeasonId, at, ct).ConfigureAwait(false);
        if (current.BoxesOpened >= parameters.DailyBoxLimit)
            return new(ItemUsability.OnCooldown, item.ItemId, item.Count);
        var color = Random.Shared.Next(4);
        var applied = await effects.ApplyAsync(new(player.AccountId, player.CharacterId, at, footprint, player),
            [new ConsumeFromContainerEffect(slot, item.ItemId, 1)], ct).ConfigureAwait(false);
        var debit = applied.Changes<ContainerConsumptionChange>().Single();
        current = current with { BoxesOpened = current.BoxesOpened + 1,
            Darts = current.Darts.SetItem(color, current.Darts[color] + 1) };
        await progress.SaveAsync(player.AccountId, active.SeasonId, current, ct).ConfigureAwait(false);
        return new(ItemUsability.Allowed, item.ItemId, debit.RemainingCount, applied)
        {
            LuckyBalloon = new(color, Snapshot(player.AccountId, active.SeasonId, current, parameters)),
        };
    }

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity player, int npcId, DateTimeOffset at, CancellationToken ct)
    {
        if (npcId != LuckyBalloonEvent.ShopNpcId) return true;
        return town.Find(player.CharacterId) is { } member && member.Session == player
            && await placement.IsSeriaRoomAsync(member.Area.TownId, member.Area.AreaId, ct).ConfigureAwait(false)
            && await ActiveAsync(at, ct).ConfigureAwait(false) is not null;
    }

    public async ValueTask<LuckyBalloonState?> StateAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (configuration is null) return null;
        var current = await ProgressAsync(account, configuration.SeasonId, at, ct).ConfigureAwait(false);
        return Snapshot(account, configuration.SeasonId, current, LuckyBalloonParameters.Parse(configuration.Parameters));
    }

    public async ValueTask RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (configuration is null || run == Guid.Empty
            || !await rules.IsRecommendedAsync(dungeonId, level, ct).ConfigureAwait(false))
            return;

        var parameters = LuckyBalloonParameters.Parse(configuration.Parameters);
        var current = await ProgressAsync(account, configuration.SeasonId, at, ct).ConfigureAwait(false);
        var maxClears = WeeklyResetLimit * parameters.ClearsPerReset;
        if (current.WeeklyClears >= maxClears) return;
        if (!await events.TryRecordConsumedRunAsync(LuckyBalloonEvent.Definition.EventId, configuration.SeasonId, account, run, ct)
            .ConfigureAwait(false)) return;
        await progress.SaveAsync(account, configuration.SeasonId, current with
        {
            WeeklyClears = current.WeeklyClears + 1,
        }, ct).ConfigureAwait(false);
    }

    public async ValueTask<LuckyBalloonResult> PlayAsync(SelectedSessionIdentity player, LuckyBalloonAction action,
        DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (configuration is null) return new(LuckyBalloonOutcome.Closed);
        if (town.Find(player.CharacterId)?.Session != player || admission.Conflict(ActivityAdmission.TownItemAction, player) is not null)
            return new(LuckyBalloonOutcome.NotInTown);

        var season = configuration.SeasonId;
        var account = player.AccountId;
        var parameters = LuckyBalloonParameters.Parse(configuration.Parameters);
        var current = await ProgressAsync(account, season, at, ct).ConfigureAwait(false);
        var board = new LuckyBalloonBoard(account, season, current.Week, current.Resets);
        var state = Snapshot(account, season, current, parameters, board);
        if (action.Kind == LuckyBalloonActionKind.Status) return new(LuckyBalloonOutcome.Status, state);
        if (action.Kind == LuckyBalloonActionKind.Reset)
        {
            if (current.Resets >= WeeklyResetLimit || current.WeeklyClears < (current.Resets + 1) * parameters.ClearsPerReset
                || current.Popped == 0)
                return new(LuckyBalloonOutcome.ResetUnavailable, state);
            current = current with { Resets = current.Resets + 1, Popped = 0 };
            await progress.SaveAsync(account, season, current, ct).ConfigureAwait(false);
            return new(LuckyBalloonOutcome.Reset, Snapshot(account, season, current, parameters));
        }

        var color = action.Color;
        if (action.Kind != LuckyBalloonActionKind.Throw || color is < 0 or > 3)
            return new(LuckyBalloonOutcome.Invalid, state);
        if (current.Darts[color] == 0) return new(LuckyBalloonOutcome.NoDart, state);
        var hits = board.Throw(current.Popped, color);
        if (hits == 0) return new(LuckyBalloonOutcome.NoTarget, state);

        var popped = current.Popped | hits;
        var completed = board.CompletedColors(popped) - board.CompletedColors(current.Popped);
        current = current with { Popped = popped, Darts = current.Darts.SetItem(color, current.Darts[color] - 1) };
        await progress.SaveAsync(account, season, current, ct).ConfigureAwait(false);
        if (completed > 0)
            await delivery.DeliverAsync(account, player.CharacterId,
                [new(parameters.RewardItemId, checked(completed * parameters.RewardCountPerColor))],
                configuration.Title, ct, ItemDeliveryMode.MailOnly).ConfigureAwait(false);
        return new(LuckyBalloonOutcome.Hit, Snapshot(account, season, current, parameters, board), BitOperations.PopCount(hits), completed);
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

    private static LuckyBalloonState Snapshot(AccountId account, string season, LuckyBalloonProgress progress,
        LuckyBalloonParameters parameters, LuckyBalloonBoard? board = null) =>
        new(progress.Darts, (board ?? new(account, season, progress.Week, progress.Resets)).Cells(progress.Popped),
            progress.WeeklyClears, progress.Resets, parameters.ClearsPerReset, WeeklyResetLimit);
}
