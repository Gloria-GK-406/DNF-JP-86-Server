using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.CareerChange;
using Dfo.Server.Protocol.Game.CharacterBuffs;
using Dfo.Server.Protocol.Game.GuildMemberInfo;
using Dfo.Server.Protocol.Game.NpcFavor;
using Dfo.Server.Protocol.Game.PvpBattle;
using Dfo.Server.Protocol.Game.PvpTotalMatchTeam;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Tests.Game.SelectCharacter;

/// <summary>
/// The entry batch cut into body segments and feature slots joins back, for any snapshot, into the batch the selection
/// sent before the cut: frame for frame, in the same order.
/// </summary>
/// <remarks>
/// The batch before the cut is rebuilt here by the rules it was made by: the factory's frames with the friend list and
/// blacklist between the wallet and the position, the guild rank and job management information inserted after the
/// user state, NPC favour after town readiness, the guild buffs appended, and the duel record and team after the last
/// hotkey frame. The join under test is the production one: <see cref="SessionEntrySlotsOrder"/> of the body's segments
/// and each feature participant's frames.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class EntryBatchSegmentationTests
{
    private static readonly PvpRecordView Record = new(3, 0, 1500, 1000, 2000, 7, 4);

    private static readonly FriendListRefresh Relations = new(
        new FriendListMessage([new(3, "pal"u8.ToArray(), 70, 12, 1)]),
        new BlacklistListResponse([new("foe"u8.ToArray(), new DateOnly(2026, 4, 1))]),
        [], []);

    public static TheoryData<string> Snapshots => ["plain", "guild member with every feature", "every feature and a team",
        "no event block", "relations"];

    [Theory]
    [MemberData(nameof(Snapshots))]
    public void The_slot_table_joins_the_segments_and_feature_frames_into_the_batch_sent_before_the_cut(string snapshot)
    {
        var (result, relations, team) = Shape(snapshot);

        var joined = EntryBatchComposition.Entry(result, relations, Record, team);

        Assert.Equal(Before(result, relations, Record, team).Select(Describe), joined.Select(Describe));
    }

    /// <summary>The slot table this test joins by, named so the remarks can point at it.</summary>
    private static IReadOnlyList<Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntrySlot> SessionEntrySlotsOrder =>
        Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntrySlots.Ordered;

    private static (SelectCharacterResult Result, FriendListRefresh Relations, PvpTotalMatchTeamView? Team) Shape(string snapshot)
    {
        var result = SelectCharacterPayloadTestData.CreateComplete();
        if (snapshot is "guild member with every feature" or "every feature and a team")
            result = result with
            {
                Character = result.Character with { CareerChange = new CharacterCareerChangeState(1, 30) },
                NpcFavor = [new NpcFavorSnapshotEntry(1, 10, 0), new NpcFavorSnapshotEntry(2, 20, 1)],
                CharacterEntry = result.CharacterEntry with
                {
                    GuildMember = new GuildMember(new(42), result.CharacterEntry.CharacterId, true, result.World.PreparedAt),
                    Public = result.CharacterEntry.Public with
                    {
                        GuildAttributes = [new GuildAttributeBonus(100, 1, 1, 1, 1), new GuildAttributeBonus(101, 2, 1, 1, 1)],
                    },
                },
            };
        if (snapshot == "no event block") result = result with { Events = null };
        var team = snapshot == "every feature and a team"
            ? new PvpTotalMatchTeamView("team", [1, 2, 3], result.Character.Identity.CharacterId)
            : null;
        return (result, snapshot == "relations" ? Relations : FriendListRefresh.None, team);
    }

    /// <summary>The batch as the selection composed it before the cut.</summary>
    private static IReadOnlyList<IGameServerMessage> Before(SelectCharacterResult result, FriendListRefresh relations,
        PvpRecordView record, PvpTotalMatchTeamView? team)
    {
        // The factory: its frames in order, the friend list and blacklist right before the position.
        var batch = EntryBatchComposition.Compose(result);
        List<IGameServerMessage> factory =
        [
            .. batch.Opening, .. batch.Body, .. batch.Events, .. batch.Wallet,
            new FriendListStateMessage(relations.Friends), new BlacklistListStateMessage(relations.Blacklist),
            .. batch.Closing,
        ];
        Assert.IsType<CharacterPositionStateMessage>(factory[factory.Count - batch.Closing.Count]);

        // The validating shell: every factory frame encoded, the feature frames inserted around it.
        var validated = new List<IGameServerMessage>();
        foreach (var message in factory)
        {
            if (message is GameStateSynchronizationMessage synchronization) _ = synchronization.EncodeBody();
            validated.Add(message);
            if (message is CurrentUserStateMessage)
            {
                validated.Add(GuildMemberInfoMessage.From(result.CharacterEntry.GuildMember));
                if (result.Character.CareerChange is { } careerChange)
                    validated.Add(new CharacterManageInfoMessage(careerChange));
            }
            if (message is TownReadyStateMessage && result.NpcFavor.Count > 0)
                validated.Add(new NpcFavorPointInfo(result.NpcFavor));
        }
        foreach (var attributes in result.CharacterEntry.Public.GuildAttributes)
            validated.Add(new CharacterBuffAdded(attributes.BuffId, State1: 1));

        // The duel record, and the team behind it, after the last hotkey frame.
        var after = validated.Count;
        for (var index = 0; index < validated.Count; index++)
            if (validated[index] is HotkeyStateMessage) after = index + 1;
        return team is null
            ? [.. validated.Take(after), new PvpRecordMessage(record), .. validated.Skip(after)]
            : [.. validated.Take(after), new PvpRecordMessage(record), new PvpTotalMatchTeamInfo(team), .. validated.Skip(after)];
    }

    /// <summary>A frame by its type and its bytes, or its value where it encodes through a registered encoder.</summary>
    private static string Describe(IGameServerMessage message) => message is GameStateSynchronizationMessage state
        ? $"{message.GetType().Name}:{Convert.ToHexString(state.EncodeBody())}"
        : message.ToString()!;
}
