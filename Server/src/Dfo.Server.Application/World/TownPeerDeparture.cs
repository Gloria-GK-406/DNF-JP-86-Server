using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

/// <summary>Who stands in a town area with a leaving session and would see it go.</summary>
internal static class TownPeers
{
    /// <summary>
    /// The exact sessions in the world standing in <paramref name="area"/> and sharing town presence, other than any
    /// session of the leaving character.
    /// </summary>
    /// <remarks>
    /// The exact generations, not the characters: a replacement on another listener sampled after this moment must
    /// not hear a departure of a presence it never saw.
    /// </remarks>
    public static IEnumerable<SelectedSessionIdentity> Of(ITownAreaDomainService townAreas, ISelectedSessionDomainService sessions,
        TownAreaKey area, SelectedSessionIdentity leaving)
    {
        foreach (var member in townAreas.Find(area)?.Members ?? [])
        {
            if (member.CharacterId != leaving.CharacterId && member.SharesTownPresence && sessions.IsInWorld(member.Session))
                yield return member.Session;
        }
    }
}

/// <summary>The leaver's town peers see it leave the area it stands in.</summary>
/// <remarks>
/// Changes nothing: the presence itself is withdrawn by the departure's fixed end. The audience is sampled with
/// everything else, before that, because asking the area afterwards would be asking about a different moment.
/// </remarks>
internal sealed class TownPeerDepartureParticipant(ITownAreaDomainService townAreas, ISelectedSessionDomainService sessions)
    : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralRuntime;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
    {
        var session = capture.Session;
        if (townAreas.Find(session.CharacterId) is not { } member || member.Session != session)
            return ValueTask.FromResult<ISessionDepartureAction?>(null);
        SelectedSessionIdentity[] audience = [.. TownPeers.Of(townAreas, sessions, member.Area, session)];
        return ValueTask.FromResult<ISessionDepartureAction?>(audience.Length == 0 ? null : new Announce(audience));
    }

    private sealed class Announce(IReadOnlyList<SelectedSessionIdentity> audience) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            context.Notify(new TownPeerDepartureNotice(audience,
                new SelectedSessionCleanupNotice(SelectedSessionCleanupNoticeKind.TownDeparture, context.Session.WireUserId)));
            return ValueTask.CompletedTask;
        }
    }
}
