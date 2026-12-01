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
    ICommandProjections projections, IGameCommandOutbox outbox, ILogger<StreetAssaultBattleProjection> logger)
{
    internal async ValueTask EnteredAsync(StreetAssaultBattleEntry entry, CancellationToken ct)
    {
        var battle = entry.Battle;
        await TownDepartureProjection.TownProjectDeparturesAsync(sessions, towns, projections, partyState,
            views, parties, entry.Departures, ct).ConfigureAwait(false);
        if (entry.Departures.Count != 2) return;

        var a = battle.Inviter.Session;
        var b = battle.Invitee.Session;
        var inviter = await views.TryLoadAsync(a, ct).ConfigureAwait(false);
        var invitee = await views.TryLoadAsync(b, ct).ConfigureAwait(false);
        if (inviter is null || invitee is null || !sessions.IsInWorld(a) || !sessions.IsInWorld(b)) return;

        var peers = PvpRoomProjector.Endpoints(battle.Sessions, onlineUsers, endpoints);
        var room = new StreetAssaultOpened(battle);
        await StreetAssaultWire.SendAsync(sessions, outbox, a, ct,
            PvpRoomProjector.Full(inviter, null), PvpRoomProjector.Full(invitee, b.WireUserId), peers, room).ConfigureAwait(false);
        await StreetAssaultWire.SendAsync(sessions, outbox, b, ct,
            PvpRoomProjector.Full(invitee, null), PvpRoomProjector.Full(inviter, a.WireUserId), peers, room).ConfigureAwait(false);
        logger.LogInformation("Street assault {Battle} loading inviter={Inviter} invitee={Invitee}", battle.Id, a.WireUserId, b.WireUserId);
    }

    internal async ValueTask LoadedAsync(StreetAssaultBattleLoad load, SelectedSessionIdentity actor, CancellationToken ct)
    {
        var loaded = new StreetAssaultLoaded(actor.WireUserId);
        IGameServerMessage[] frames = load.Start ? [loaded, new StreetAssaultStarted()] : [loaded];
        foreach (var session in load.Battle.Sessions)
            await StreetAssaultWire.SendAsync(sessions, outbox, session, ct, frames).ConfigureAwait(false);
        logger.LogInformation("Street assault {Battle} loaded={Actor} start={Started}", load.Battle.Id, actor.WireUserId, load.Start);
    }

    internal async ValueTask FinishedAsync(StreetAssaultBattleFinish finish, CancellationToken ct)
    {
        if (!finish.Restored) return;
        var admissions = new List<TownAreaAdmission>();
        foreach (var admitted in finish.Returns)
        {
            var session = admitted.Request.Session;
            var close = new StreetAssaultClosed(weakness.For(session.CharacterId).Value);
            IGameServerMessage[] frames = finish.Defeated is { } defeated
                ? [new StreetAssaultFallen(defeated.WireUserId), new StreetAssaultEnded(), close]
                : [new StreetAssaultEnded(), close];
            await StreetAssaultWire.SendAsync(sessions, outbox, session, ct, frames).ConfigureAwait(false);
            if (await views.TryLoadAsync(session, ct).ConfigureAwait(false) is { } view)
                admissions.Add(new(new TownAreaEntry(session, view, admitted.Request.Position), admitted.Change, null));
        }

        if (admissions.Count > 0)
            await TownArrivalProjection.ProjectAsync(sessions, towns, views, outbox, weakness, false, projections,
                new PartyTownProjectionDelivery(parties, towns, sessions, projections, partyState), admissions, ct)
                .ConfigureAwait(false);

        foreach (var admitted in finish.Returns)
        {
            var session = admitted.Request.Session;
            var text = finish.Defeated is null ? "街头争霸已结束。"
                : finish.Defeated == session ? "街头争霸结束，你战败了。" : "街头争霸结束，你获胜了。";
            await StreetAssaultWire.SendAsync(sessions, outbox, session, ct,
                new GameServerNoticeMessage(text, GameServerNoticeModes.ChatLine)).ConfigureAwait(false);
        }
        logger.LogInformation("Street assault {Battle} ended defeated={Defeated} returned={Returned}",
            finish.Battle.Id, finish.Defeated?.WireUserId, finish.Returns.Count);
    }
}
