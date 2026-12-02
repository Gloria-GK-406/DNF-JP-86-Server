using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Characters;

/// <summary>Stores where the leaving session stood, before anything moves the character.</summary>
/// <remarks>
/// Only a session that entered the world has a position of its own to store, and whether its channel keeps positions
/// is the channel's answer, not something kept beside the session; neither may be borrowed from a replaced session.
/// A channel that cannot be resolved fails this participant, as does a host without position storage.
/// </remarks>
internal sealed class SelectedSessionPositionDepartureParticipant(
    IOnlineCharacterRuntimeDomainService runtime,
    IChannelEntryDomainService channels,
    IEnumerable<ISelectedSessionPositionPersistence> persistence) : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.PositionPersistence;

    public async ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
    {
        var session = capture.Session;
        if (runtime.PositionOf(session) is not { } standing) return null;
        var channel = await channels.ResolveAsync(session.ListenerPort, CancellationToken.None).ConfigureAwait(false);
        return channel.IsTransient ? null : new Persist(persistence.SingleOrDefault(), session, standing);
    }

    private sealed class Persist(ISelectedSessionPositionPersistence? persistence, SelectedSessionIdentity session,
        CharacterPositionState standing) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken) =>
            persistence is null
                ? throw new InvalidOperationException("Selected-session position persistence is unavailable.")
                : persistence.PersistAsync(session.AccountId, session.CharacterId, standing, CancellationToken.None);
    }
}
