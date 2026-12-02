using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.GuildPresence;

/// <summary>Tells a guild member's fellow members that it came online, on which channel.</summary>
/// <remarks>
/// Only on a channel the presence frame can carry (1 to 255). An ordinary roster read failure drops the notice and
/// is logged; the entry continues without it. The roster is read outside any transaction, as a read needs none.
/// </remarks>
internal sealed class GuildPresenceEntryParticipant(IGuildMembershipQueryDomainService guilds, ISelectedSessionDomainService sessions,
    ILogger<GuildPresenceEntryParticipant> logger) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.GuildPresence;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (context.Snapshot.CharacterEntry.GuildMember is null || context.Channel.ChannelId is not (> 0 and <= byte.MaxValue))
            return;
        var channel = (byte)context.Channel.ChannelId;
        var session = context.Session;
        IReadOnlyList<GuildRosterEntry> roster;
        try
        {
            roster = await guilds.ReadRosterEntriesAsync(session.CharacterId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (SessionEntryFailures.CanUseFallback(error))
        {
            logger.LogWarning(error, "Guild arrival notice dropped for character {Character}: reading its guild failed",
                session.CharacterId.Value);
            roster = [];
        }

        if (GuildPresenceAudience.FromRoster(session.CharacterId, roster) is not { } audience || !sessions.IsInWorld(session))
            return;

        await context.Frames.NotifyAsync(new NotificationAudience.TheseCharacters(audience.OtherMembers),
            new GuildMemberPresenceChanged(audience.Character, audience.Name, channel, session), cancellationToken).ConfigureAwait(false);
    }
}
