using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Guilds;

/// <summary>The leaver's guild mates hear it went offline.</summary>
/// <remarks>
/// As for friends: only a session that entered the world, and not when the character's successor is already in the
/// world; the roster is read while the session is held, and a failed read is logged and costs only this notice.
/// </remarks>
internal sealed class GuildDepartureParticipant(ISelectedSessionDomainService sessions, IGuildMembershipQueryDomainService guilds,
    ILogger<GuildDepartureParticipant> logger) : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralRuntime;

    public async ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
    {
        var session = capture.Session;
        if (sessions.StandingOf(session) is not { Phase: SelectedSessionPhase.InWorld }) return null;
        var character = session.CharacterId;
        if (sessions.TryGetInWorld(character, out var current) && current != session) return null;
        try
        {
            var roster = await guilds.ReadRosterEntriesAsync(character, CancellationToken.None).ConfigureAwait(false);
            return GuildPresenceAudience.FromRoster(character, roster) is { } audience ? new Announce(audience) : null;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Guild departure notice dropped for character {Character}: reading its guild failed",
                character.Value);
            return null;
        }
    }

    private sealed class Announce(GuildPresenceAudience audience) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            context.Notify(new GuildDepartureNotice(audience));
            return ValueTask.CompletedTask;
        }
    }
}
