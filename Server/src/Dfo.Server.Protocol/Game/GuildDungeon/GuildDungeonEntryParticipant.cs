using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.GuildDungeon;

/// <summary>Shows the selected character its guild's dungeon progress, or an empty one outside a guild.</summary>
/// <remarks>
/// Only when the frames after the completion marker are sent. The progress is read outside any transaction, as a
/// read needs none.
/// </remarks>
internal sealed class GuildDungeonEntryParticipant(IGuildDungeonDomainService guildDungeons) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.GuildDungeon;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (!context.SendsTrailingFrames) return;
        var message = context.Snapshot.CharacterEntry.GuildMember is null
            ? new GuildDungeonInfoMessage(null)
            : new GuildDungeonInfoMessage(await guildDungeons.ReadAsync(context.Session.CharacterId, cancellationToken)
                .ConfigureAwait(false));
        await context.Frames.RegisterAsync(message, cancellationToken).ConfigureAwait(false);
    }
}
