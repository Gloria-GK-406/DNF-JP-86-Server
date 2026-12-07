using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.StreetAssault;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Protocol.Tests.Game.SelectCharacter;
using Dfo.Server.Testing;

namespace Dfo.Server.Protocol.Tests.Game.TownProjection;

public sealed class TownPresenceNotificationTests
{
    internal static StreetAssaultTownFlags NoStreetAssaultFlags() => new(new StreetAssaultTownFlagProbes(false, false),
        TestRequired.Absent<ITownAreaDomainService>(), TestRequired.Absent<ISelectedSessionDomainService>(),
        TestRequired.Absent<ISelectedCharacterCurrentViewDomainService>(), TestRequired.Absent<ICommandProjections>());

    [Fact]
    public void Newcomer_receives_existing_identity_visibility_position_then_full_roster()
    {
        var source = SelectCharacterPayloadTestData.CreateComplete();
        var newcomer = Participant(source, new CharacterId(60), x: 100);
        var existing = Participant(source, new CharacterId(61), x: 300);
        var state = new TownPresenceSynchronizationState(1, 0, newcomer, [existing]);

        var messages = TownPresenceMessages.ForNewcomer(state);

        Assert.Collection(
            messages,
            message => Assert.IsType<CurrentUserStateMessage>(message),
            message => Assert.Equal(Dfo.Server.Data.Guilds.GuildMedalAura.None, Assert.IsType<TownReadyStateMessage>(message).MedalAura),
            message => Assert.IsType<UserVisibilityMessage>(message),
            message => Assert.IsType<UserAreaNotification>(message),
            message =>
            {
                var roster = Assert.IsType<AreaUsersNotification>(message);
                Assert.Equal([60, 61], roster.Users.Select(value => (int)value.WireUserId));
                Assert.Equal([100, 300], roster.Users.Select(value => (int)value.X));
            });
    }

    [Fact]
    public async Task Existing_character_receives_identity_visibility_position_then_full_roster()
    {
        var source = SelectCharacterPayloadTestData.CreateComplete();
        var newcomer = Participant(source, new CharacterId(60), x: 100);
        var existing = Participant(source, new CharacterId(61), x: 300);
        var state = new TownPresenceSynchronizationState(1, 0, newcomer, [existing]);

        var messages = await new TownParticipantPublishedHandler(NoStreetAssaultFlags(), TestRequired.DisabledPublicUpgrade).ComposeAsync(
            new NotificationRecipient(new CharacterId(61), new NetworkConnectionId("Game:61")),
            new TownParticipantPublished(state),
            CancellationToken.None);

        Assert.Collection(
            messages,
            message => Assert.IsType<CurrentUserStateMessage>(message),
            message => Assert.Equal(Dfo.Server.Data.Guilds.GuildMedalAura.None, Assert.IsType<TownReadyStateMessage>(message).MedalAura),
            message => Assert.IsType<UserVisibilityMessage>(message),
            message => Assert.IsType<UserAreaNotification>(message),
            message =>
            {
                var roster = Assert.IsType<AreaUsersNotification>(message);
                Assert.Equal([61, 60], roster.Users.Select(value => (int)value.WireUserId));
                Assert.Equal([300, 100], roster.Users.Select(value => (int)value.X));
            });
    }

    [Fact]
    public void Both_sides_receive_the_other_characters_active_mood_after_the_area_roster()
    {
        var source = SelectCharacterPayloadTestData.CreateComplete();
        var newcomer = Participant(source, new CharacterId(60), x: 100, mood: 4);
        var existing = Participant(source, new CharacterId(61), x: 300, mood: 1);
        var ordinary = Participant(source, new CharacterId(62), x: 500);
        var state = new TownPresenceSynchronizationState(1, 0, newcomer, [existing, ordinary]);

        AssertMoodAfterRoster(TownPresenceMessages.ForNewcomer(state), 61, 1);
        AssertMoodAfterRoster(TownPresenceMessages.ForExistingCharacter(state, new CharacterId(61)), 60, 4);
    }

    [Theory]
    [InlineData(TownDisguiseModelKind.Npc, 6, 1)]
    [InlineData(TownDisguiseModelKind.Monster, 1, 2)]
    [InlineData(TownDisguiseModelKind.Creature, 10083, 3)]
    public void A_late_observer_gets_the_current_disguise_after_the_area_roster(
        TownDisguiseModelKind kind, int modelId, int wireKind)
    {
        var source = SelectCharacterPayloadTestData.CreateComplete();
        var newcomer = Participant(source, new CharacterId(60), x: 100);
        var normal = Participant(source, new CharacterId(61), x: 300);
        var disguised = normal with { Public = normal.Public with { TownDisguise = new(kind, modelId) } };
        var messages = TownPresenceMessages.ForNewcomer(new(1, 0, newcomer, [disguised]));

        var refresh = Assert.IsType<CurrentUserStateMessage>(Assert.Single(messages.SkipWhile(x => x is not AreaUsersNotification).Skip(1)));
        var activeBody = refresh.EncodeBody();
        Assert.Equal((byte)0, activeBody[0]);
        Assert.Equal((ushort)61, BinaryPrimitives.ReadUInt16LittleEndian(activeBody.AsSpan(41)));
        Assert.Equal((byte)wireKind, activeBody[^36]);
        Assert.Equal(modelId, BinaryPrimitives.ReadInt32LittleEndian(activeBody.AsSpan(activeBody.Length - 35, 4)));

        var clearBody = (refresh with { Public = normal.Public }).EncodeBody();
        Assert.Equal(new byte[5], clearBody.AsSpan(clearBody.Length - 36, 5).ToArray());
        Assert.Equal(activeBody.AsSpan(0, activeBody.Length - 36).ToArray(), clearBody.AsSpan(0, clearBody.Length - 36).ToArray());
        Assert.Equal(activeBody.AsSpan(activeBody.Length - 31).ToArray(), clearBody.AsSpan(clearBody.Length - 31).ToArray());
    }

    private static void AssertMoodAfterRoster(
        IEnumerable<IServerNetworkMessage> messages,
        ushort expectedWireUserId,
        ushort expectedMood)
    {
        // Before the roster, the public record supplies identity and appearance for spawning.
        var arrivals = messages.TakeWhile(message => message is not AreaUsersNotification)
            .OfType<CurrentUserStateMessage>();
        var initial = Assert.Single(arrivals, message => message.Character.Identity.CharacterId.Value == expectedWireUserId);
        var afterRoster = messages.SkipWhile(message => message is not AreaUsersNotification).Skip(1);
        var refresh = Assert.IsType<CurrentUserStateMessage>(Assert.Single(afterRoster));
        var body = refresh.EncodeBody();
        Assert.Equal((byte)0, body[0]);
        Assert.Equal(expectedWireUserId, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(41)));
        Assert.Equal(expectedMood, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(body.Length - 5)));
        Assert.Equal(initial.EncodeBody(), body);
    }

    [Fact]
    public async Task Position_event_composes_the_A21_position_notification()
    {
        var messages = await new TownPositionChangedHandler().ComposeAsync(
            new NotificationRecipient(new CharacterId(61), new NetworkConnectionId("Game:61")),
            new TownPositionChanged(60, 123, 456, 5, 104),
            CancellationToken.None);

        var message = Assert.IsType<UserPositionNotification>(Assert.Single(messages));
        Assert.Equal((ushort)60, message.WireUserId);
        Assert.Equal((short)123, message.X);
        Assert.Equal((short)456, message.Y);
        Assert.Equal((byte)5, message.Direction);
        Assert.Equal((ushort)104, message.Trailer);
    }

    [Fact]
    public async Task Area_roster_reconciliation_composes_the_scoped_authoritative_roster()
    {
        var messages = await new TownAreaRosterReconciledHandler(NoStreetAssaultFlags(), TestRequired.DisabledPublicUpgrade).ComposeAsync(
            new NotificationRecipient(new CharacterId(61), new NetworkConnectionId("Game:61")),
            new TownAreaRosterReconciled(
                1,
                2,
                [new AreaUserPresence(61, 300, 200, 5, 0)]),
            CancellationToken.None);

        var message = Assert.IsType<AreaUsersNotification>(Assert.Single(messages));
        Assert.Equal((byte)1, message.TownId);
        Assert.Equal((byte)2, message.AreaId);
        var remaining = Assert.Single(message.Users);
        Assert.Equal((ushort)61, remaining.WireUserId);
        Assert.Equal((short)300, remaining.X);
        Assert.Equal((short)200, remaining.Y);
        Assert.Equal((byte)5, remaining.Direction);
    }

    private static TownParticipantEntryState Participant(
        Dfo.Server.Data.Game.SelectCharacterResult source,
        CharacterId characterId,
        short x,
        int mood = 0)
    {
        var character = source.Character with
        {
            Identity = source.Character.Identity with { CharacterId = characterId },
        };
        var publicState = source.CharacterEntry.Public;
        return new TownParticipantEntryState(
            character,
            publicState with { Condition = publicState.Condition with { MoodValue = mood } },
            [],
            source.CharacterEntry.Features.Pets,
            source.World.Channel.Spawn with
            {
                TownId = 1,
                AreaId = 0,
                X = x,
                Y = 200,
                Direction = 5,
            });
    }
}
