using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class MahjongDomainService(IEventPersistence events, IEventPeriodRuleService periods,
    IMahjongPersistence store, MahjongRuleService rules, IDailyResetRuleService reset,
    ISelectedSessionDomainService sessions, ICharacterDomainService characters, ITownAreaDomainService towns,
    IChannelEntryDomainService channels, IItemDeliveryDomainService delivery,
    IEventManagementDomainService managed) : IMahjongDomainService
{
    public async ValueTask<TownNpcDisplay?> ReadNpcDisplayAsync(byte town, byte area, int? changedEventId,
        DateTimeOffset at, CancellationToken ct)
    {
        if (changedEventId is not (null or MahjongDefinition.EventId)
            || !await rules.HasPlazaAsync(town, area, ct).ConfigureAwait(false))
            return null;
        return new(MahjongRuleService.TableAt(town, area),
            await managed.IsOpenAsync<MahjongEvent>(at, ct).ConfigureAwait(false));
    }

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset at,
        CancellationToken ct) =>
        npcId != MahjongRuleService.TableNpc
        || (towns.Find(session.CharacterId) is { } visit && visit.Session == session
            && await rules.HasPlazaAsync(visit.Area.TownId, visit.Area.AreaId, ct).ConfigureAwait(false)
            && await AvailabilityAsync(session, at, ct).ConfigureAwait(false) is not null);

    public async ValueTask<MahjongAvailability?> AvailabilityAsync(SelectedSessionIdentity session, DateTimeOffset at,
        CancellationToken ct)
    {
        if (await OpenAsync(at, ct).ConfigureAwait(false) is not { } configuration
            || !await EligibleAsync(session, configuration.Definition, ct).ConfigureAwait(false))
            return null;

        var day = await store.ReadAsync(session.AccountId, configuration.Season, reset.PeriodStart(at).ToUnixTimeSeconds(), ct)
            .ConfigureAwait(false);
        return new(MahjongRuleService.Attempts(configuration.Definition, day), configuration.Settings.PromptWindow);
    }

    public async ValueTask<MahjongMove> PlayAsync(SelectedSessionIdentity session, MahjongAction action, byte value,
        DateTimeOffset at, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session) || towns.Find(session.CharacterId) is not { } town || town.Session != session)
            return new();
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await OpenAsync(at, ct).ConfigureAwait(false) is not { } configuration
            || !await EligibleAsync(session, configuration.Definition, ct).ConfigureAwait(false))
            return new();

        var date = reset.PeriodStart(at).ToUnixTimeSeconds();
        var day = await store.ReadAsync(session.AccountId, configuration.Season, date, ct).ConfigureAwait(false);
        var definition = configuration.Definition;
        var attempts = MahjongRuleService.Attempts(definition, day);
        var current = day.Hand is { } hand && hand.Owner == session && hand.TownVisit == town.VisitId ? hand : null;
        if (action == MahjongAction.Start)
        {
            var fresh = value == 1;
            if (fresh ? attempts == 0 || current is { Stage: not MahjongStage.Finished }
                : current is not { Stage: MahjongStage.NextRound } || value != current.Round + 1 || value > definition.Rounds.Length)
                return new();

            var deck = MahjongRuleService.NewDeck();
            var next = new MahjongHand(fresh ? Guid.NewGuid() : current!.GameId, session, town.VisitId, value,
                MahjongStage.Draw, definition.Rounds[value - 1].Exchanges, deck[..13], deck, 13);
            await store.SaveAsync(session.AccountId, configuration.Season, date,
                day with { Hand = next, Spent = day.Spent + (fresh ? 1 : 0) }, ct).ConfigureAwait(false);
            return new(Board(next, MahjongRuleService.Evaluate(next.Tiles).Groups), fresh ? attempts - 1 : null);
        }

        if (current is null) return new();
        MahjongHand updated;
        byte[] markers;
        if (action == MahjongAction.Draw && value == 0 && current.Stage == MahjongStage.Draw)
        {
            var tiles = current.Tiles.Append(current.Deck[current.DeckIndex]).ToArray();
            var round = definition.Rounds[current.Round - 1];
            var groups = MahjongRuleService.Evaluate(tiles);
            markers = groups.Groups;
            var won = groups.Count >= round.Groups;
            var left = current.DrawsLeft - 1;
            var outcome = won ? MahjongOutcome.Won : left == 0 ? MahjongOutcome.Lost : MahjongOutcome.Playing;
            var stage = outcome switch
            {
                MahjongOutcome.Playing => MahjongStage.Discard,
                MahjongOutcome.Won when current.Round < definition.Rounds.Length => MahjongStage.NextRound,
                _ => MahjongStage.Finished,
            };
            updated = current with { Tiles = tiles, DeckIndex = current.DeckIndex + 1, DrawsLeft = left, Outcome = outcome, Stage = stage };
            if (won && configuration.Settings.AwardTickets)
            {
                var options = new ItemDeliveryOptions(null, $"mahjong:{current.GameId:N}:{current.Round}")
                {
                    MailExpiresAt = at.AddDays(15),
                };
                await delivery.GrantByMailAsync(session.AccountId, session.CharacterId,
                    [new(round.RewardItem, round.RewardCount)], "麻将挑战", ct, options).ConfigureAwait(false);
            }
        }
        else if (action == MahjongAction.Discard && current.Stage == MahjongStage.Discard
            && Array.IndexOf(current.Tiles, value) is >= 0 and var index)
        {
            updated = current with { Tiles = [.. current.Tiles.Take(index), .. current.Tiles.Skip(index + 1)], Stage = MahjongStage.Draw };
            markers = MahjongRuleService.Evaluate(updated.Tiles).Groups;
        }
        else
        {
            return new();
        }
        await store.SaveAsync(session.AccountId, configuration.Season, date, day with { Hand = updated }, ct).ConfigureAwait(false);
        return new(Board(updated, markers));
    }

    private static MahjongBoard Board(MahjongHand hand, byte[] markers) =>
        new(hand.Round, hand.DrawsLeft, hand.Outcome, hand.Tiles, markers);

    public async ValueTask<bool> RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset at,
        CancellationToken ct)
    {
        if (run == Guid.Empty) return false;
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await OpenAsync(at, ct).ConfigureAwait(false) is not { } configuration
            || level < MahjongRuleService.MinimumLevel(configuration.Definition)
            || !await rules.IsRecommendedAsync(dungeonId, level, ct).ConfigureAwait(false))
            return false;

        var definition = configuration.Definition;
        var date = reset.PeriodStart(at).ToUnixTimeSeconds();
        var day = await store.ReadAsync(account, configuration.Season, date, ct).ConfigureAwait(false);
        if (day.Clears >= (definition.MaximumAttempts - 1) * definition.ClearsPerAttempt
            || !await store.CreditRunAsync(account, configuration.Season, run, ct).ConfigureAwait(false))
            return false;
        var updated = day with { Clears = day.Clears + 1 };
        await store.SaveAsync(account, configuration.Season, date, updated, ct).ConfigureAwait(false);
        return MahjongRuleService.Attempts(definition, updated) > MahjongRuleService.Attempts(definition, day);
    }

    private async ValueTask<bool> EligibleAsync(SelectedSessionIdentity session, MahjongDefinition definition, CancellationToken ct) =>
        (await channels.ResolveAsync(session.ListenerPort, ct).ConfigureAwait(false)).Kind == ChannelEntryKind.General
        && await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is { } progress
        && progress.Level >= MahjongRuleService.MinimumLevel(definition);

    private async ValueTask<OpenMahjong?> OpenAsync(DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await events.ConfigurationAsync(MahjongDefinition.EventId, ct).ConfigureAwait(false);
        if (configuration?.State is null || !periods.IsActive(configuration, at)) return null;
        return new(configuration.SeasonId, await rules.LoadAsync(configuration, ct).ConfigureAwait(false),
            MahjongEvent.ReadSettings(configuration.Parameters));
    }

    private sealed record OpenMahjong(string Season, MahjongDefinition Definition, MahjongSettings Settings);
}
