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
        if (Messages(panel, session, now, includeRoster) is { } messages)
            await outbox.RegisterExplicitAsync(session.ConnectionId, new(messages, []), ct).ConfigureAwait(false);
    }

    /// <summary>What <paramref name="session"/> is shown of <paramref name="panel"/>; null when it is shown nothing.</summary>
    /// <remarks>
    /// Nothing for a panel without members, and without the roster nothing unless the session's own character holds
    /// a lease.
    /// </remarks>
    public static IReadOnlyList<IGameServerMessage>? Messages(GuildVolunteerPanel panel, SelectedSessionIdentity session,
        DateTimeOffset now, bool includeRoster) =>
        panel.Members.Count == 0 || !includeRoster && !panel.Leases.Any(lease => lease.Owner == session.CharacterId)
            ? null
            : GuildVolunteerUpdateHandler.ForCharacter(session.CharacterId, session.WireUserId, new(panel, now, includeRoster));
}
