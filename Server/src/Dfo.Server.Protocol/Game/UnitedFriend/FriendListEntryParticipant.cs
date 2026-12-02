using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.UnitedFriend;

/// <summary>The selected character's friend list and blacklist, between the wallet and the position in the entry batch.</summary>
/// <remarks>
/// The entry batch carries the real friend list and the blacklist behind it (RQ-038): the real list where the
/// reference has its 0x0111, and the blacklist right behind it, because the full list wipes the client's blacklist
/// and nothing else in entry restores it. Read inside the entry's transaction, after the writes before the snapshot:
/// every friend's channel is where that friend is at this moment.
/// </remarks>
internal sealed class FriendListEntryParticipant(ICharacterRelationQueryDomainService relations,
    ICharacterIdentityQueryDomainService identities, ISelectedSessionDomainService sessions,
    IChannelEntryDomainService channels, TimeProvider clock, ILogger<FriendListEntryParticipant> logger)
    : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.BatchRelations;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        var session = context.Session;
        var refresh = await FriendListRefresh.BuildAsync(session.CharacterId, relations, identities, sessions, channels,
            clock.LocalTimeZone, cancellationToken).ConfigureAwait(false);
        foreach (var skipped in refresh.SkippedFriends)
            logger.LogWarning("Friend entry left out of entry character={CharacterId} target={Target}: NOTI 0x0111 cannot carry it ({NameBytes}-byte name, level {Level}, grow {Grow}, or a repeated name)",
                session.CharacterId.Value, skipped.Character.Value, skipped.Name.Length, skipped.Level, skipped.GrowType);
        foreach (var skipped in refresh.SkippedBlacklist)
            logger.LogWarning("Blacklist entry left out of entry character={CharacterId} target={Target}: its {NameBytes}-byte name does not fit CMD 0x0078",
                session.CharacterId.Value, skipped.Character.Value, skipped.Name.Length);
        foreach (var message in ValidatedFrames(refresh))
            await context.Frames.RegisterAsync(message, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// <see cref="Frames"/>, each encoded once here, inside the transaction, as the rest of the batch is: a list that
    /// cannot be encoded fails the entry before anything of it is registered.
    /// </summary>
    internal static IReadOnlyList<GameStateSynchronizationMessage> ValidatedFrames(FriendListRefresh relations)
    {
        var frames = Frames(relations);
        foreach (var message in frames)
            _ = message.EncodeBody();
        return frames;
    }

    /// <summary>What this slot adds to the batch: the friend list, then the blacklist.</summary>
    internal static IReadOnlyList<GameStateSynchronizationMessage> Frames(FriendListRefresh relations) =>
        [new FriendListStateMessage(relations.Friends), new BlacklistListStateMessage(relations.Blacklist)];
}
