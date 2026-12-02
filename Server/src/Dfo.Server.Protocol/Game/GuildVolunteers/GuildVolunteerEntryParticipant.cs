using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.GuildVolunteers;

/// <summary>Shows a guild member the guild's volunteer roster and its own rental.</summary>
/// <remarks>
/// Only when the frames after the completion marker are sent and only for a guild member; anyone else opens no unit.
/// The panel is read in a write transaction that protects the selected session alone, as every volunteer projection
/// reads it: the appearance reader enlists item custody and creature facets even when it only projects them. The
/// moment the rental is shown at is taken before that transaction opens.
/// </remarks>
internal sealed class GuildVolunteerEntryParticipant(IGuildVolunteerDomainService volunteers, TimeProvider clock)
    : ISessionEntryParticipant
{
    internal const string UnitName = "guild-volunteer-projection";

    public SessionEntrySlot Slot => SessionEntrySlots.GuildVolunteer;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (context.SendsTrailingFrames && context.Snapshot.CharacterEntry.GuildMember is not null)
            context.Then(new Project(volunteers, clock.GetUtcNow()));
        return ValueTask.CompletedTask;
    }

    private sealed class Project(IGuildVolunteerDomainService volunteers, DateTimeOffset now) : ISessionEntryStep
    {
        public string UnitName => GuildVolunteerEntryParticipant.UnitName;

        public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
        {
            var session = context.Session;
            var panel = await volunteers.ReadAsync(session.CharacterId, cancellationToken).ConfigureAwait(false);
            if (GuildVolunteerDelivery.Messages(panel, session, now, includeRoster: true) is { } messages)
                await context.Frames.RegisterExplicitAsync(new GameExplicitMessageDelivery(messages, []), cancellationToken)
                    .ConfigureAwait(false);
        }
    }
}
