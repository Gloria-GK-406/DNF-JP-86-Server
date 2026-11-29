using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.GuildVolunteers;

internal static class GuildVolunteerDelivery
{
    public static async ValueTask SendAsync(IGuildVolunteerDomainService volunteers, ICommandWorkUnits units,
        IGameCommandOutbox outbox, CommandExecutionContext execution, SelectedSessionIdentity session, DateTimeOffset now,
        bool includeRoster, CancellationToken ct)
    {
        // The appearance reader enlists item custody and creature facets even when it only projects them.
        var panel = await units.WriteAsync(execution, new("guild-volunteer-projection", [new(session, null)]),
            (_, token) => volunteers.ReadAsync(session.CharacterId, token), ct).ConfigureAwait(false);
        if (panel.Members.Count == 0 || !includeRoster && !panel.Leases.Any(lease => lease.Owner == session.CharacterId))
            return;
        var messages = GuildVolunteerUpdateHandler.ForCharacter(session.CharacterId, session.WireUserId,
            new(panel, now, includeRoster));
        await outbox.RegisterExplicitAsync(session.ConnectionId, new(messages, []), ct).ConfigureAwait(false);
    }
}
