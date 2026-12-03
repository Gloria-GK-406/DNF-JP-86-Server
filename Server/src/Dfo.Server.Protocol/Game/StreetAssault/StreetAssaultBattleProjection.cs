using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.PvpRoom;
using Dfo.Server.Protocol.Game.TownProjection;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.StreetAssault;

internal sealed class StreetAssaultBattleProjection(ISelectedSessionDomainService sessions,
    ISelectedCharacterCurrentViewDomainService views, IOnlineUserQueryDomainService onlineUsers,
    IGameSessionEndpointDomainService endpoints, ITownAreaDomainService towns, IPartyService parties,
    IPartyProjectionStateDomainService partyState, IWeaknessDomainService weakness,
    ICommandProjections projections, IGameCommandOutbox outbox, StreetAssaultResultNotices results,
    StreetAssaultTownFlags flags, TownReturnProjection townReturn,
    ILogger<StreetAssaultBattleProjection> logger)
{
    internal async ValueTask EnteredAsync(StreetAssaultBattleEntry entry, CancellationToken ct)
    {
        var battle = entry.Battle;
        await TownDepartureProjection.TownProjectDeparturesAsync(sessions, towns, projections, partyState,
            views, parties, entry.Departures, ct).ConfigureAwait(false);
        if (entry.Departures.Count != 2) return;

        var a = battle.Inviter.Session;
        var b = battle.Invitee.Session;
        _ = results.Take(a);
        _ = results.Take(b);
        var inviter = await views.TryLoadAsync(a, ct).ConfigureAwait(false);
        var invitee = await views.TryLoadAsync(b, ct).ConfigureAwait(false);
        if (inviter is null || invitee is null || !sessions.IsInWorld(a) || !sessions.IsInWorld(b)) return;

        var peers = PvpRoomProjector.Endpoints(battle.Sessions, onlineUsers, endpoints);
        var room = new StreetAssaultOpened(battle);
        // Clear bystanders from each fighter's town scene before switching to Assault mode.
        var aInTown = Presence(battle.Inviter, inviter.World.Channel.Spawn.AreaState);
        var bInTown = Presence(battle.Invitee, invitee.World.Channel.Spawn.AreaState);
        var aRoster = new AreaUsersNotification(battle.Area.TownId, battle.Area.AreaId, [aInTown, bInTown]);
        var bRoster = new AreaUsersNotification(battle.Area.TownId, battle.Area.AreaId, [bInTown, aInTown]);
        await StreetAssaultParticipantDelivery.PublishAsync(projections, [a],
            [PvpRoomProjector.Full(inviter, null), PvpRoomProjector.Full(invitee, b.WireUserId), aRoster, peers, room], ct)
            .ConfigureAwait(false);
        await StreetAssaultParticipantDelivery.PublishAsync(projections, [b],
            [PvpRoomProjector.Full(invitee, null), PvpRoomProjector.Full(inviter, a.WireUserId), bRoster, peers, room], ct)
            .ConfigureAwait(false);
        logger.LogInformation("Street assault {Battle} loading inviter={Inviter} invitee={Invitee}", battle.Id, a.WireUserId, b.WireUserId);
    }

    private static AreaUserPresence Presence(TownReturnRequest request, byte areaState) =>
        new(request.Session.WireUserId, request.Position.X, request.Position.Y, request.Position.Direction, areaState);

    internal async ValueTask LoadedAsync(StreetAssaultBattleLoad load, SelectedSessionIdentity actor, CancellationToken ct)
    {
        var loaded = new StreetAssaultLoaded(actor.WireUserId);
        IGameServerMessage[] frames = load.Start ? [loaded, new StreetAssaultStarted()] : [loaded];
        await StreetAssaultParticipantDelivery.PublishAsync(projections, load.Battle.Sessions, frames, ct).ConfigureAwait(false);
        if (load.Start) await flags.ShowAsync(load.Battle, ct).ConfigureAwait(false);
        logger.LogInformation("Street assault {Battle} loaded={Actor} start={Started}", load.Battle.Id, actor.WireUserId, load.Start);
    }

    internal ValueTask<bool> HealthReportedAsync(StreetAssaultBattle battle, SelectedSessionIdentity actor,
        byte percent, CancellationToken ct) => flags.ReportHealthAsync(battle.Id, actor, percent, ct);

    internal async ValueTask FinishedAsync(StreetAssaultBattleFinish finish, CancellationToken ct)
    {
        if (!finish.Restored) return;
        await flags.RemoveAsync(finish.Battle.Id, ct).ConfigureAwait(false);
        var admissions = new List<TownAreaAdmission>();
        foreach (var admitted in finish.Returns)
        {
            var session = admitted.Request.Session;
            var close = new StreetAssaultClosed(weakness.For(session.CharacterId).Value);
            IGameServerMessage[] frames = finish.Defeated is { } defeated
                ? [new StreetAssaultFallen(defeated.WireUserId), new StreetAssaultEnded(), close]
                : [new StreetAssaultEnded(), close];
            await StreetAssaultParticipantDelivery.PublishAsync(projections, [session], frames, ct).ConfigureAwait(false);
            if (await views.TryLoadAsync(session, ct).ConfigureAwait(false) is { } view)
                admissions.Add(new(new TownAreaEntry(session, view, admitted.Request.Position), admitted.Change, null));
        }

        if (admissions.Count > 0)
            await TownArrivalProjection.ProjectAsync(sessions, towns, views, outbox, weakness, false, projections,
                new PartyTownProjectionDelivery(parties, towns, sessions, projections, partyState), townReturn, admissions, ct)
                .ConfigureAwait(false);

        foreach (var admitted in finish.Returns)
        {
            var session = admitted.Request.Session;
            var text = finish.Reason switch
            {
                StreetAssaultFinishReason.Defeat when finish.Defeated == session => "街头争霸结束，你战败了。",
                StreetAssaultFinishReason.Defeat => "街头争霸结束，你获胜了。",
                StreetAssaultFinishReason.BattleExpired => "街头争霸时间到，本局未分胜负。",
                StreetAssaultFinishReason.LoadExpired => "街头争霸因加载超时而取消。",
                StreetAssaultFinishReason.Disconnected => "街头争霸因对手断线而结束。",
                _ => "街头争霸因有人离场而结束。",
            };
            results.Put(session, text);
        }
        logger.LogInformation("Street assault {Battle} ended reason={Reason} defeated={Defeated} returned={Returned}",
            finish.Battle.Id, finish.Reason, finish.Defeated?.WireUserId, finish.Returns.Count);
    }

    internal async ValueTask<bool> ShowResultAsync(SelectedSessionIdentity session, CancellationToken ct)
    {
        if (results.Take(session) is not { } text) return false;
        var delivery = await StreetAssaultParticipantDelivery.PublishAsync(projections, [session], [new GameServerNoticeMessage(text)], ct)
            .ConfigureAwait(false);
        return delivery.Attempts.Any(attempt => attempt.RegistrationAccepted);
    }

    internal async ValueTask ShowDueResultsAsync(CancellationToken ct)
    {
        foreach (var session in results.Due()) await ShowResultAsync(session, ct).ConfigureAwait(false);
    }
}

// Exact-session delivery state, used only on the gameplay executor. The fallback also clears notices
// for clients that disconnect or never send the native town-load acknowledgement.
internal sealed class StreetAssaultResultNotices(TimeProvider clock)
{
    private readonly Dictionary<SelectedSessionIdentity, (string Text, DateTimeOffset Deadline)> pending = [];

    internal void Put(SelectedSessionIdentity session, string text) => pending[session] = (text, clock.GetUtcNow().AddSeconds(5));
    internal string? Take(SelectedSessionIdentity session) => pending.Remove(session, out var notice) ? notice.Text : null;
    internal SelectedSessionIdentity[] Due() => pending.Where(entry => entry.Value.Deadline <= clock.GetUtcNow())
        .Select(entry => entry.Key).ToArray();
}
