using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Data.Game;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.CareerChange;
using Dfo.Server.Protocol.Game.CharacterBuffs;
using Dfo.Server.Protocol.Game.GuildMemberInfo;
using Dfo.Server.Protocol.Game.NpcFavor;
using Dfo.Server.Protocol.Game.PvpBattle;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.UnitedFriend;

namespace Dfo.Server.Protocol.Tests.Game.SelectCharacter;

/// <summary>
/// The entry batch joined the way the session entry joins it: the batch slots of <see cref="SessionEntrySlots.Ordered"/>
/// in order, the body's segment at each body slot and, at each feature slot, the frames its production participant
/// hands over for the same snapshot.
/// </summary>
/// <remarks>
/// Before the entry batch was cut into slots, a test read it from the factory whole. These are the three views it
/// read, each now joined from the production pieces rather than from a second copy of the order: which slots take
/// part is all a view decides.
/// </remarks>
internal static class EntryBatchComposition
{
    /// <summary>
    /// The snapshot's own frames with the friend list and blacklist at their place, none of them encoded -- what the
    /// factory once produced from a snapshot and the relations.
    /// </summary>
    public static IReadOnlyList<GameStateSynchronizationMessage> Body(SelectCharacterResult result, FriendListRefresh relations, SelectedCharacterEntryBody? body = null)
    {
        var batch = Compose(result, body);
        return [.. Join(slot => SelectedCharacterEntryBody.BatchSegment(slot)!(batch), slot => slot == SessionEntrySlots.BatchRelations
            ? FriendListEntryParticipant.Frames(relations) : null).Cast<GameStateSynchronizationMessage>()];
    }

    /// <summary>
    /// The batch with every feature frame but the duel record, each body and relation frame encoded as it is handed
    /// over -- what the validating factory once produced.
    /// </summary>
    public static IReadOnlyList<IGameServerMessage> Validated(SelectCharacterResult result, FriendListRefresh relations) =>
        Entry(result, relations, record: null, team: null);

    /// <summary>The whole batch the selected character is sent, the duel record and team included.</summary>
    /// <param name="record">The duel record, left out when null.</param>
    public static IReadOnlyList<IGameServerMessage> Entry(SelectCharacterResult result, FriendListRefresh relations,
        PvpRecordView? record, PvpTotalMatchTeamView? team) =>
        JoinValidated(Compose(result), slot =>
            slot == SessionEntrySlots.BatchAfterUserState ? GuildMemberInfoEntryParticipant.Frames(result)
            : slot == SessionEntrySlots.BatchAfterGuildMember ? CareerChangeEntryParticipant.Frames(result)
            : slot == SessionEntrySlots.BatchAfterHotkeys ? record is null ? [] : PvpRecordEntryParticipant.Frames(record, team)
            : slot == SessionEntrySlots.BatchAfterTownReady ? NpcFavorEntryParticipant.Frames(result)
            : slot == SessionEntrySlots.BatchRelations ? FriendListEntryParticipant.ValidatedFrames(relations)
            : slot == SessionEntrySlots.BatchTail ? GuildAttributeBuffEntryParticipant.Frames(result)
            : throw new InvalidOperationException($"Batch slot {slot.Name} has no participant here; add it."));

    internal static SelectedCharacterEntryBatch Compose(SelectCharacterResult result, SelectedCharacterEntryBody? body = null)
    {
        var session = SelectedSessionIdentity.Create(result.Account.AccountId, result.Character.Identity.CharacterId, new("entry-test"), 1, 10011);
        return (body ?? ProtocolAlgorithmFixture.EntryBody()).ComposeBatchAsync(result, session, default).GetAwaiter().GetResult();
    }

    private static IReadOnlyList<IGameServerMessage> JoinValidated(SelectedCharacterEntryBatch batch,
        Func<SessionEntrySlot, IReadOnlyList<IGameServerMessage>?> feature) =>
        Join(slot => SelectedCharacterEntryBody.ValidateBatchSegment(SelectedCharacterEntryBody.BatchSegment(slot)!(batch)), feature);

    /// <summary>The batch slots in table order: a body slot's segment, then each feature slot's frames, null leaving it out.</summary>
    private static IReadOnlyList<IGameServerMessage> Join(
        Func<SessionEntrySlot, IReadOnlyList<GameStateSynchronizationMessage>> body,
        Func<SessionEntrySlot, IReadOnlyList<IGameServerMessage>?> feature)
    {
        var first = SessionEntrySlots.OrderOf(SessionEntrySlots.BatchOpening);
        var last = SessionEntrySlots.OrderOf(SessionEntrySlots.BatchTail);
        var joined = new List<IGameServerMessage>();
        for (var index = first; index <= last; index++)
        {
            var slot = SessionEntrySlots.Ordered[index];
            joined.AddRange(slot.Owner == SessionEntrySlotOwner.EntryBody ? body(slot) : feature(slot) ?? []);
        }
        return joined;
    }
}
