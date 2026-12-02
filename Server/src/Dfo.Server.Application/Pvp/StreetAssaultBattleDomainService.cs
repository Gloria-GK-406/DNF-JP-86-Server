using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Pvp;

/// <remarks>
/// Both fighters are busy with a battle for as long as it is held here, a finished one waiting for its town return
/// included. A battle is held and let go only as the transaction that opened or finished it commits, so each writes
/// the activity store at once at that point.
/// </remarks>
internal sealed class StreetAssaultBattleDomainService(StreetAssaultProbes probes, TimeProvider clock, StreetAssaultRuleService rules,
    ISelectedSessionDomainService sessions, ITownAreaDomainService towns, ITownTransitDomainService transit,
    IDomainTransactionAccessor transactions, ILogger<StreetAssaultBattleDomainService> logger, CharacterActivityStore activities)
    : IStreetAssaultBattleDomainService
{
    private readonly Dictionary<SelectedSessionIdentity, State> active = [];
    private uint nextId;

    public bool Enabled => probes.Battles;

    public StreetAssaultBattle? Find(SelectedSessionIdentity session) => active.GetValueOrDefault(session)?.Battle;

    public StreetAssaultBattleEntry? Open(StreetAssaultInvitation invitation)
    {
        if (!Enabled || Find(invitation.Inviter) is not null || Find(invitation.Invitee) is not null
            || towns.Find(invitation.Inviter.CharacterId) is not { SharesTownPresence: true } a
            || towns.Find(invitation.Invitee.CharacterId) is not { SharesTownPresence: true } b || a.Area != b.Area
            || a.Session != invitation.Inviter || b.Session != invitation.Invitee)
            return null;

        var battle = new StreetAssaultBattle(nextId + 1, a.Area,
            new(a.Session, a.Area.ChannelId, a.Position), new(b.Session, b.Area.ChannelId, b.Position));
        var entry = new StreetAssaultBattleEntry(battle);
        Stage(() =>
        {
            nextId = battle.Id;
            var now = clock.GetUtcNow();
            try
            {
                entry.Departed(transit.LeaveTown(battle.Sessions, TownAreaDepartureReason.StreetAssault));
            }
            catch (Exception error)
            {
                logger.LogWarning(error, "Street assault {Battle} could not move both fighters", battle.Id);
            }

            Set(new(battle, entry.Departures.Count == 2 ? now + rules.LoadLimit : now));
            return ValueTask.CompletedTask;
        });
        return entry;
    }

    public StreetAssaultBattleLoad? ReportLoad(SelectedSessionIdentity session)
    {
        if (!active.TryGetValue(session, out var state) || state.Finish is not null || !Playable(state)) return null;
        var inviter = state.Battle.Inviter.Session == session;
        if (inviter ? state.InviterLoaded : state.InviteeLoaded) return null;
        var updated = inviter ? state with { InviterLoaded = true } : state with { InviteeLoaded = true };
        if (updated.Fighting) updated = updated with { Deadline = clock.GetUtcNow() + rules.BattleLimit };
        Stage(() =>
        {
            Set(updated);
            return ValueTask.CompletedTask;
        });
        return new(updated.Battle, updated.Fighting);
    }

    public StreetAssaultBattleFinish? ReportDeath(SelectedSessionIdentity session, byte attackerSeat)
    {
        if (!active.TryGetValue(session, out var state) || !state.Fighting || state.Finish is not null || !Playable(state))
            return null;
        var opponentSeat = session == state.Battle.Inviter.Session ? 1 : 0;
        return attackerSeat == byte.MaxValue || attackerSeat == opponentSeat
            ? Finish(state, StreetAssaultFinishReason.Defeat, session) : null;
    }

    public StreetAssaultBattleFinish? Leave(SelectedSessionIdentity session) =>
        active.TryGetValue(session, out var state) && state.Finish is null ? Finish(state, StreetAssaultFinishReason.Left) : null;

    // A battle already finished but still waiting for its town return finishes as it was; only who goes back changes.
    public StreetAssaultBattleFinish? Depart(SelectedSessionIdentity session) =>
        active.TryGetValue(session, out var state) ? Finish(state, StreetAssaultFinishReason.Disconnected, leaving: session) : null;

    public IReadOnlyList<StreetAssaultBattle> Due() => active.Values.Distinct().Where(state => !Playable(state))
        .Select(state => state.Battle).ToArray();

    public StreetAssaultBattleFinish? Expire(StreetAssaultBattle battle)
    {
        if (!active.TryGetValue(battle.Inviter.Session, out var state) || state.Battle != battle || Playable(state))
            return null;
        var reason = !battle.Sessions.All(sessions.IsInWorld) ? StreetAssaultFinishReason.Disconnected
            : state.Fighting ? StreetAssaultFinishReason.BattleExpired : StreetAssaultFinishReason.LoadExpired;
        return Finish(state, reason);
    }

    private bool Playable(State state) => state.Deadline > clock.GetUtcNow() && state.Battle.Sessions.All(sessions.IsInWorld);

    /// <param name="leaving">A fighter whose session is leaving: it is not sent back to town.</param>
    private StreetAssaultBattleFinish Finish(State state, StreetAssaultFinishReason reason, SelectedSessionIdentity? defeated = null,
        SelectedSessionIdentity? leaving = null)
    {
        var battle = state.Battle;
        var finish = state.Finish ?? new StreetAssaultBattleFinish(battle, reason, defeated);
        TownReturnRequest[] returning = [.. new[] { battle.Inviter, battle.Invitee }.Where(fighter => fighter.Session != leaving)];
        Stage(async () =>
        {
            try
            {
                finish.Restore(await transit.ReturnToTownAsync(returning, CancellationToken.None).ConfigureAwait(false));
                foreach (var session in battle.Sessions) active.Remove(session);
                Track(battle.Sessions);
            }
            catch (Exception error)
            {
                // Keep the frozen result until the town admissions succeed on a later tick.
                Set(state with { Finish = finish, Deadline = clock.GetUtcNow().AddSeconds(1) });
                logger.LogWarning(error, "Street assault {Battle} will retry its town return", battle.Id);
            }
        });
        return finish;
    }

    private void Set(State state)
    {
        // Only a fighter that found no battle before finds one now; an update leaves the others' answer as it was.
        SelectedSessionIdentity[] opened = [.. state.Battle.Sessions.Where(session => !active.ContainsKey(session))];
        foreach (var session in state.Battle.Sessions) active[session] = state;
        Track(opened);
    }

    /// <summary>Writes whether each of <paramref name="fighters"/> now finds a battle.</summary>
    private void Track(IEnumerable<SelectedSessionIdentity> fighters)
    {
        foreach (var session in fighters)
        {
            if (active.ContainsKey(session)) activities.Hold(CharacterActivity.StreetAssaultBattle, session, ActivityWrite.Immediate);
            else activities.Drop(CharacterActivity.StreetAssaultBattle, session, ActivityWrite.Immediate);
        }
    }

    private void Stage(Func<ValueTask> apply)
    {
        GameplayWriteAssertion.Writing(nameof(StreetAssaultBattleDomainService));
        var transaction = transactions.Current is { IsReadOnly: false } current ? current
            : throw new InvalidOperationException("Street assault battle changes require a writable transaction.");
        transaction.Enlist(this, () => new Changes()).Actions.Add(apply);
    }

    private sealed record State(StreetAssaultBattle Battle, DateTimeOffset Deadline,
        bool InviterLoaded = false, bool InviteeLoaded = false, StreetAssaultBattleFinish? Finish = null)
    {
        public bool Fighting => InviterLoaded && InviteeLoaded;
    }

    private sealed class Changes : ITransactionParticipant
    {
        internal List<Func<ValueTask>> Actions { get; } = [];
        public bool CommitCanFail => false;
        public ValueTask PrepareAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
        public async ValueTask CommitAsync(CancellationToken cancellationToken)
        {
            foreach (var apply in Actions) await apply().ConfigureAwait(false);
        }
        public ValueTask RollbackAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
