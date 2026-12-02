using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.MarriageHousing;

/// <summary>Initializes the selected character's housing for the day.</summary>
internal sealed class HousingEntryParticipant(ISelectedSessionDomainService sessions, IMarriageHousingDomainService housing)
    : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.Housing;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) =>
        _ = await InitializeAsync(sessions, housing, context.Session, cancellationToken).ConfigureAwait(false);

    /// <summary>Initializes <paramref name="session"/>'s housing; false, and nothing done, once it is no longer selected.</summary>
    /// <remarks>
    /// The session has not entered the world yet, so what is asked is whether it is still the selected one -- a session
    /// whose connection was revoked under it is not.
    /// </remarks>
    internal static async ValueTask<bool> InitializeAsync(ISelectedSessionDomainService sessions,
        IMarriageHousingDomainService housing, SelectedSessionIdentity session, CancellationToken cancellationToken)
    {
        if (!sessions.IsSelected(session)) return false;
        await housing.InitializeAsync(session.AccountId, session.CharacterId, cancellationToken).ConfigureAwait(false);
        return true;
    }
}
