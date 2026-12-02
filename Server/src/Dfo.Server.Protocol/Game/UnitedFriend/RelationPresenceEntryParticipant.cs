using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.UnitedFriend;

/// <summary>Tells the characters keeping the selected one as a friend or recent partner that it came online.</summary>
/// <remarks>
/// RQ-050: the characters keeping this one as a friend are told it came online, with its channel.
/// After publication, so the session the handler reads the channel from is in the world; after
/// any older session's cleanup was delivered, so its friends hear the departure first. Not tied
/// to the post-marker frames: those are the newcomer's own, and this goes to other people.
/// The observers are read outside any transaction, as a read needs none.
/// </remarks>
internal sealed class RelationPresenceEntryParticipant(ICharacterRelationQueryDomainService relations,
    ISelectedSessionDomainService sessions) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.RelationPresence;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        var session = context.Session;
        var observers = await FriendObservers.InWorldAsync(session.CharacterId, relations, sessions, cancellationToken)
            .ConfigureAwait(false);
        if (observers.Count > 0 && sessions.IsInWorld(session))
            await context.Frames.NotifyAsync(new NotificationAudience.TheseCharacters(observers),
                new FriendCameOnline(session.CharacterId), cancellationToken).ConfigureAwait(false);

        var recent = FriendObservers.InWorld(await relations.ObserversOfAsync(session.CharacterId,
            CharacterRelationKind.RecentPartner, cancellationToken).ConfigureAwait(false), session.CharacterId, sessions);
        if (recent.Count > 0 && sessions.IsInWorld(session))
            await context.Frames.NotifyAsync(new NotificationAudience.TheseCharacters(recent),
                new RecentPartnerPresenceChanged(session.CharacterId), cancellationToken).ConfigureAwait(false);
    }
}
