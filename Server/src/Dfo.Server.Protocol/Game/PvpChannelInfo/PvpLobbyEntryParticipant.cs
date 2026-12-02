using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Protocol.Game.PvpDailyMission;
using Dfo.Server.Protocol.Game.PvpTotalMatchTeam;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.PvpChannelInfo;

/// <summary>Brings the selected character into the duel lobby publication planned for it.</summary>
/// <remarks>
/// Only when the frames after the completion marker are sent and publication planned a lobby. In order: the lobby
/// snapshot, the session marked ready, the total-match candidates when the account's team names this character its
/// representative, the daily missions on a channel that supports matchmaking, and last the ready duellists told of
/// the newcomer. The team is read here, outside any transaction, rather than carried from the entry batch. The
/// candidate and mission projections are built over the coordinator's outbox for this call only.
/// </remarks>
internal sealed class PvpLobbyEntryParticipant(ISelectCharacterSessionEntryDomainService sessionEntry,
    IPvpTotalMatchTeamDomainService teams, IPvpRoomQueryDomainService rooms, IPvpTotalMatchCandidateQueryDomainService candidates,
    IPvpDailyMissionQueryDomainService missions, IPvpColosseumDomainService colosseum, TimeProvider clock) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.PvpLobby;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (!context.SendsTrailingFrames || context.Publication.PvpLobby is not { } pvp) return;
        var session = context.Session;
        var snapshot = context.Snapshot;
        var channel = context.Channel;
        await context.Frames.RegisterExplicitAsync(new GameExplicitMessageDelivery([new PvpLobbySnapshotMessage(pvp)], []),
            cancellationToken).ConfigureAwait(false);
        var publication = sessionEntry.PlanPvpPublication(session, snapshot);
        sessionEntry.MarkPvpReady(session, snapshot);
        var team = await teams.ReadAsync(session.AccountId, cancellationToken).ConfigureAwait(false);
        if (team?.Representative == session.CharacterId)
            await new PvpTotalMatchCandidateProjection(rooms, candidates, context.Outbox, clock)
                .ProjectLobbyAsync(session, channel, cancellationToken).ConfigureAwait(false);
        if (channel.SupportsMatchmaking)
            await new PvpDailyMissionProjection(missions, context.Outbox, colosseum)
                .ProjectAsync(session, channel, cancellationToken).ConfigureAwait(false);
        // The command decided who; telling them is a separate step, and this is the shape
        // that pairing takes everywhere from here on. What this used to do instead was build
        // a delivery plan out of connections the domain service had looked up for it.
        if (publication.Audience.Count > 0)
            await context.Frames.NotifyAsync(new NotificationAudience.TheseCharacters(publication.Audience),
                new PvpParticipantPublished(publication.Newcomer), cancellationToken).ConfigureAwait(false);
    }
}
