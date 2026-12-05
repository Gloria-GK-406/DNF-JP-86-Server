using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class CardGameDomainService(CardGameRuleService rules, CardGameEntrance entrance,
    IEventManagementDomainService managed, IEventPersistence events, ICardGamePersistence store,
    ITownAreaDomainService towns, ICharacterActivityAdmission activity,
    ICharacterBusinessInventoryDomainService inventory, IBusinessInventorySlotDomainService slots,
    IItemPlacementRuleService placements, IItemLifecycleDomainService lifecycle, IItemDeliveryDomainService delivery,
    IDailyResetRuleService days, TimeProvider clock) : ICardGameDomainService
{
    public async ValueTask<TownNpcDisplay?> ReadNpcDisplayAsync(byte town, byte area, int? changedEventId,
        DateTimeOffset at, CancellationToken ct)
    {
        if (entrance.Town != town || entrance.Area != area
            || changedEventId is not null && changedEventId != CardGameEvent.Definition.EventId
                && changedEventId != CardGameCompoundEvent.Definition.EventId)
            return null;

        var game = await events.ConfigurationAsync(CardGameEvent.Definition.EventId, ct);
        var compound = await events.ConfigurationAsync(CardGameCompoundEvent.Definition.EventId, ct);
        if (game is null && compound is null) return null;

        var visible = (game is not null && await managed.IsOpenAsync<CardGameEvent>(at, ct))
            || (compound is not null && await managed.IsOpenAsync<CardGameCompoundEvent>(at, ct));
        return new(new(town, area, new(entrance.X, entrance.Y) { NpcId = CardGameEntrance.NativeNpcId }, FacesLeft: false), visible);
    }

    public async ValueTask<CardGameStatus?> ReadStatusAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        if (await events.ConfigurationAsync(CardGameEvent.Definition.EventId, ct) is not { } game
            || !await managed.IsOpenAsync<CardGameEvent>(at, ct))
            return null;
        return rules.Status(await ProgressAsync(account, game.SeasonId, at, ct));
    }

    public async ValueTask<CardGameStatus?> ReadArrivalStatusAsync(SelectedSessionIdentity session, byte town, byte area,
        DateTimeOffset at, CancellationToken ct)
    {
        if (entrance.Town != town || entrance.Area != area
            || towns.Find(session.CharacterId) is not { } visit || visit.Session != session
            || visit.Area.TownId != town || visit.Area.AreaId != area)
            return null;

        return await ReadStatusAsync(session.AccountId, at, ct);
    }

    public async ValueTask<CardGameTurnReceipt?> PlayAsync(SelectedSessionIdentity session, CardGameMove move, CancellationToken ct)
    {
        if (await FindVisitAsync(session, ct) is not { } visit) return null;
        var now = clock.GetUtcNow();
        await events.AcquireWriteAsync(ct);
        if (!await managed.IsOpenAsync<CardGameEvent>(now, ct)) return null;
        var config = await events.ConfigurationAsync(CardGameEvent.Definition.EventId, ct);
        if (config is null) return null;

        var progress = await ProgressAsync(session.AccountId, config.SeasonId, now, ct);
        var match = progress.Match;
        if (match is not null && (match.Connection != session.ConnectionId.Value || match.Generation != session.ConnectionGeneration
            || match.Visit != visit.VisitId || match.EventRevision != config.Revision
            || now - match.StartedAt >= TimeSpan.FromMinutes(30)))
            match = null;

        CardGameTurn turn;
        switch (move.Action)
        {
            case CardGameAction.Start:
                if (match is not null || (uint)move.Difficulty >= (uint)progress.Attempts.Length
                    || progress.Attempts[move.Difficulty] >= CardGameRuleService.AttemptsPerDifficulty
                    || move.Cards.Length != CardGameRuleService.DeckSize || move.Cards.Distinct().Count() != CardGameRuleService.DeckSize)
                    return null;
                foreach (var id in move.Cards)
                    if (!await CarriesAsync(session, id, now, ct)) return null;

                var opponent = rules.Deal(move.Difficulty);
                progress.Attempts[move.Difficulty]++;
                progress = progress with { Match = new(session.ConnectionId.Value, session.ConnectionGeneration,
                    visit.VisitId, config.Revision, now, move.Difficulty, [.. move.Cards], opponent) };
                turn = new(move.Action, move.Cards, opponent);
                break;

            case CardGameAction.Play:
                if (match is null) return null;
                var index = Array.IndexOf(match.Player, move.Card);
                if (index < 0) return null;
                var bit = 1 << index;
                if ((match.UsedCards & bit) != 0 || !await CarriesAsync(session, move.Card, now, ct)) return null;

                var player = rules.Definition.Cards[move.Card];
                var enemy = rules.Definition.Cards[match.Opponent[match.Rounds]];
                var won = CardGameRuleService.Wins(player, enemy);
                var wins = match.Wins + (won ? 1 : 0);
                var rounds = match.Rounds + 1;
                var result = wins >= 3 ? 1 : rounds - wins >= 3 ? 2 : 0;
                var remaining = match.Player.Select((id, position) => (match.UsedCards & (1 << position)) != 0 ? 0 : id).ToArray();
                turn = new(move.Action, remaining, match.Opponent, won ? 1 : 2, result, index, enemy.ItemId, match.Rounds);
                progress = progress with
                {
                    Match = result == 0 ? match with { Rounds = rounds, Wins = wins, UsedCards = match.UsedCards | bit } : null,
                    SpecialWins = progress.SpecialWins + (player.Type == 0 && enemy.Type == 10 ? 1 : 0),
                    CompletedGames = progress.CompletedGames + (result != 0 ? 1 : 0),
                    DailyWins = progress.DailyWins + (result == 1 ? 1 : 0),
                };
                if (result == 1) progress.WinsByDifficulty[match.Difficulty]++;
                break;

            case CardGameAction.Exit:
                if (match is null) return null;
                progress = progress with { Match = null };
                turn = new(move.Action, [], []);
                break;

            case CardGameAction.Claim:
                if ((uint)move.Reward >= (uint)rules.Definition.Rewards.Length) return null;
                var reward = rules.Definition.Rewards[move.Reward];
                if (progress.RewardStatus(reward, move.Reward) != 1) return null;

                await delivery.DeliverAsync(session.AccountId, session.CharacterId, [new(reward.ItemId, reward.Count)],
                    config.Title, ct, ItemDeliveryMode.MailOnly);
                progress = progress with { Claimed = progress.Claimed | (1 << move.Reward) };
                turn = new(move.Action, [], []);
                break;

            default:
                return null;
        }

        await store.SaveAsync(session.AccountId, config.SeasonId, progress, ct);
        return new(turn, rules.Status(progress));
    }

    public async ValueTask<CardGameCompoundReceipt?> CompoundAsync(SelectedSessionIdentity session, BusinessSlot first, BusinessSlot second,
        IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (await FindVisitAsync(session, ct) is null) return null;
        var now = clock.GetUtcNow();
        await events.AcquireWriteAsync(ct);
        if (!await managed.IsOpenAsync<CardGameCompoundEvent>(now, ct)) return null;

        var sameSlot = first == second;
        var firstCost = await ReadCostAsync(first, sameSlot ? 2 : 1);
        var secondCost = sameSlot ? firstCost : await ReadCostAsync(second, 1);
        if (firstCost is null || secondCost is null) return null;

        var product = rules.Compound(firstCost.Card, secondCost.Card);
        var placement = await placements.PlacementForAsync(product.ItemId, ct);
        if (placement is not { WorldClass: ItemWorldClass.Interchangeable } || !IsCardSpace(placement.Destination.Space))
            return null;
        var costs = sameSlot ? new[] { firstCost } : new[] { firstCost, secondCost };
        foreach (var cost in costs)
            await ItemContainerOperations.ConsumeAsync(cost.Slot.Container, cost.Item, cost.Count, lifecycle, ct);

        var reward = await delivery.DeliverAsync(session.AccountId, session.CharacterId, [new(product.ItemId, 1)
        {
            PlacementConstraint = new(placement.Destination, placement.StackLimit),
        }], "三国英豪卡牌合成", ct, ItemDeliveryMode.InventoryOnly);
        var output = reward.Inventory.Single();
        var changes = new List<InventorySlotEffectChange>(3) { new(output.Slot, output.Snapshot) };
        foreach (var cost in costs)
        {
            var slot = cost.Slot.Slot;
            if (slot == output.Slot) continue;
            var held = await cost.Slot.Container.GetAsync(slot.Index, ct);
            changes.Add(new(slot, held?.Snapshot));
        }
        footprint.RecordInventorySlots(session, changes.Select(change => change.Slot).ToArray());

        CardGameStatus? status = null;
        if (await managed.IsOpenAsync<CardGameEvent>(now, ct)
            && await events.ConfigurationAsync(CardGameEvent.Definition.EventId, ct) is { } config)
        {
            var progress = await ProgressAsync(session.AccountId, config.SeasonId, now, ct);
            progress = progress with { Compounds = progress.Compounds + 1 };
            await store.SaveAsync(session.AccountId, config.SeasonId, progress, ct);
            status = rules.Status(progress);
        }

        return new(firstCost.Card.ItemId, secondCost.Card.ItemId, product.ItemId,
            product.Grade > Math.Min(firstCost.Card.Grade, secondCost.Card.Grade), changes, now, status);

        async ValueTask<Cost?> ReadCostAsync(BusinessSlot slot, int count)
        {
            if (!IsCardSpace(slot.Space) || slots.Find(session.CharacterId, slot) is not { } bound
                || await bound.Container.GetAsync(slot.Index, ct) is not { IsPile: true } item
                || item.Count < count || !IsUsable(item, now) || !rules.Definition.Cards.TryGetValue(item.ItemId, out var card))
                return null;
            return new(bound, item, card, count);
        }
    }

    private async ValueTask<TownAreaMember?> FindVisitAsync(SelectedSessionIdentity session, CancellationToken ct)
    {
        if (towns.Find(session.CharacterId) is not { } visit || visit.Session != session
            || activity.Conflict(ActivityAdmission.TownItemAction, session) is not null)
            return null;
        var area = visit.Area;
        if (area.TownId == entrance.Town && area.AreaId == entrance.Area)
            return visit;
        return await rules.NativeCampHasNpcAsync(area.TownId, area.AreaId, ct) ? visit : null;
    }

    private async ValueTask<CardGameProgress> ProgressAsync(AccountId account, string season, DateTimeOffset at, CancellationToken ct)
    {
        var day = days.PeriodDay(at);
        var progress = await store.LoadAsync(account, season, ct);
        return progress?.ForDay(day, rules.DailyRewards) ?? CardGameProgress.Empty(day);
    }

    private async ValueTask<bool> CarriesAsync(SelectedSessionIdentity session, int id, DateTimeOffset at, CancellationToken ct) =>
        rules.Definition.Cards.ContainsKey(id)
        && await inventory.FindCarriedItemsAsync(session.CharacterId, id, ct) is { } items
        && items.Any(item => item.BusinessSlot is { } slot && IsCardSpace(slot.Space) && IsUsable(item, at));

    private static bool IsCardSpace(BusinessInventorySpace space) =>
        space is BusinessInventorySpace.Material or BusinessInventorySpace.ExpertMaterial;

    private static bool IsUsable(ItemReference item, DateTimeOffset at)
    {
        var snapshot = item.Snapshot;
        return !snapshot.IsMirror && snapshot.EquipmentLockId == 0 && snapshot.SortLockFlag == 0
            && !snapshot.Lifetime.IsExpired(at);
    }

    private sealed record Cost(BoundInventorySlot Slot, ItemReference Item, EventPlayingCard Card, int Count);
}
