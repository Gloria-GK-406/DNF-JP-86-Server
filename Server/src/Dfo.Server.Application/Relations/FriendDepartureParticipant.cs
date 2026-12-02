using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Relations;

/// <summary>Whoever keeps the leaver as a friend or a recent partner, and is in the world, hears it went offline.</summary>
/// <remarks>
/// <para>
/// Only a session that entered the world was announced online, so only its end is announced; and when the
/// character's own successor is already in the world it has announced the character online, which telling its
/// friends it left would contradict. The keepers and the name are read while the session is still held.
/// </para>
/// <para>
/// A failed read costs these notices and nothing else. It is logged rather than counted as a departure failure,
/// which would make a return to selection close its connection.
/// </para>
/// </remarks>
internal sealed class FriendDepartureParticipant(
    ISelectedSessionDomainService sessions,
    ICharacterRelationQueryDomainService relations,
    ICharacterIdentityQueryDomainService identities,
    ILogger<FriendDepartureParticipant> logger) : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralRuntime;

    public async ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
    {
        var session = capture.Session;
        if (sessions.StandingOf(session) is not { Phase: SelectedSessionPhase.InWorld }) return null;
        try
        {
            return await ReadAsync(session).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Friend departure notice dropped for character {Character}: reading its friends failed",
                session.CharacterId.Value);
            return null;
        }
    }

    private async ValueTask<ISessionDepartureAction?> ReadAsync(SelectedSessionIdentity session)
    {
        var character = session.CharacterId;
        if (sessions.TryGetInWorld(character, out var current) && current != session) return null;
        var friends = await InWorldObserversAsync(character, CharacterRelationKind.Friend).ConfigureAwait(false);
        var recent = await InWorldObserversAsync(character, CharacterRelationKind.RecentPartner).ConfigureAwait(false);
        if (friends.Length == 0 && recent.Length == 0) return null;
        return (await identities.ReadAsync([character], CancellationToken.None).ConfigureAwait(false))
            .TryGetValue(character, out var identity)
            ? new Announce(character, identity.Name, friends, recent)
            : null;
    }

    private async ValueTask<CharacterId[]> InWorldObserversAsync(CharacterId character, CharacterRelationKind kind) =>
    [
        .. (await relations.ObserversOfAsync(character, kind, CancellationToken.None).ConfigureAwait(false))
            .Where(observer => observer != character && sessions.TryGetInWorld(observer, out _)).Distinct(),
    ];

    private sealed class Announce(CharacterId character, byte[] name, IReadOnlyList<CharacterId> friends,
        IReadOnlyList<CharacterId> recent) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            if (friends.Count > 0) context.Notify(new FriendDepartureNotice(character, name, friends));
            if (recent.Count > 0) context.Notify(new RecentPartnerDepartureNotice(character, name, recent));
            return ValueTask.CompletedTask;
        }
    }
}
