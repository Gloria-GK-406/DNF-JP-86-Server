using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol;
using Dfo.Server.Protocol.Game.CustomizeSkillCommands;
using Dfo.Server.Protocol.Game.ResetSkillCommands;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Characters;

public sealed class SkillCommandCustomizationTests
{
    [Fact]
    public async Task Set_and_reset_only_touch_the_active_page_of_the_session_group()
    {
        await using var fixture = CreateFixture(out var outbound, SkillGroup.Duel);
        await fixture.SeedAsync();
        fixture.Sql("""
            INSERT INTO character_skill_builds(character_id,build_id,unlocked) VALUES(71,0,1),(71,1,1);
            INSERT INTO character_pvp_skill_state(character_id,skills_initialized,active_skill_build) VALUES(71,1,1);
            INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level,extra_values)
            VALUES(71,'pvp',0,13,1,4,X'0308'),(71,'pvp',1,7,1,3,NULL),(71,'pvp',1,8,2,1,X'08');
            UPDATE characters SET account_id=1 WHERE character_id=72;
            INSERT INTO account_hotkey_options(account_id,key_type,payload) VALUES(1,0,X'1234');
            """);
        outbound.BeforeSend = () => Assert.Equal(1, fixture.Scalar(
            "SELECT COUNT(*) FROM character_skills WHERE character_id=71 AND mode='pvp' AND page_index=1 AND extra_values=X'090108'"));

        await Dispatch(fixture, 0x014b, [1, 1, 0, 3, 9, 1, 8], 1);
        Assert.True(Assert.IsType<CustomizeSkillCommandsResponse>(Assert.Single(outbound.Messages)).Success);
        var duel = (await fixture.State.ReadAsync(new(71), default, SkillGroup.Duel))!;
        Assert.Equal<byte>([9, 1, 8], duel.Pages[1].Skills.Single(skill => skill.SkillId == 1).ExtraValues);

        outbound.BeforeSend = null;
        await Dispatch(fixture, 0x014c, [], 2);
        await Dispatch(fixture, 0x014c, [], 3);
        Assert.Equal(2, outbound.Messages.OfType<ResetSkillCommandsResponse>().Count(result => result.Success));

        await using var reloaded = new LearningFixture(fixture.Path);
        var rows = await reloaded.Services.GetRequiredService<ICharacterSkillTable>()
            .ReadEntryAsync(new(71), default, SkillGroup.Duel);
        Assert.Equal<byte>([3, 8], Assert.Single(rows, row => row.PageIndex == 0).ExtraValues);
        Assert.Collection(rows.Where(row => row.PageIndex == 1),
            first => { Assert.Equal((7, 1, 3), (first.Slot, first.SkillId, first.Level)); Assert.Empty(first.ExtraValues); },
            second => { Assert.Equal((8, 2, 1), (second.Slot, second.SkillId, second.Level)); Assert.Empty(second.ExtraValues); });
        Assert.Equal(2, reloaded.Scalar("SELECT COUNT(*) FROM character_skills WHERE character_id=71 AND mode='pve' AND extra_values IS NOT NULL"));
        Assert.Equal(1, reloaded.Scalar("SELECT COUNT(*) FROM character_skills WHERE character_id=72 AND extra_values=X'06'"));
        Assert.Equal(1, reloaded.Scalar("SELECT COUNT(*) FROM account_hotkey_options WHERE account_id=1 AND payload=X'1234'"));
    }

    [Fact]
    public async Task Full_width_skill_ids_and_duplicate_or_unlearned_skills_are_validated_before_writing()
    {
        await using var fixture = CreateFixture(out var outbound);
        fixture.Content.Definitions.Add(LearningContent.Definition(257));
        fixture.Content.Definitions.Add(LearningContent.Definition(258) with { IsActive = false });
        fixture.Content.Definitions.Add(LearningContent.Definition(259) with { AllowsCommandCustomization = false });
        await fixture.SeedAsync();
        fixture.Sql("""
            INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level)
            VALUES(71,'pve',0,10,257,1),(71,'pve',0,11,258,1),(71,'pve',0,12,259,1);
            """);

        await Dispatch(fixture, 0x014b, [2, 1, 0, 1, 8, 2, 0, 1, 8], 1);
        await Dispatch(fixture, 0x014b, [2, 1, 0, 1, 8, 1, 0, 1, 4], 2);
        await Dispatch(fixture, 0x014b, [1, 2, 1, 1, 8], 3);
        await Dispatch(fixture, 0x014b, [1, 1, 0, 1, 7], 4);
        await Dispatch(fixture, 0x014b, [1, 3, 1, 1, 8], 5);
        await Dispatch(fixture, 0x014b, [1, 1, 1, 6, 9, 10, 11, 12, 0, 4], 6);
        await Dispatch(fixture, 0x014b, [1, 1, 1, 2, 0, 4], 7);
        Assert.Equal([false, false, false, false, false, false, true],
            outbound.Messages.OfType<CustomizeSkillCommandsResponse>().Select(result => result.Success));

        Assert.Equal(1, fixture.Scalar("SELECT COUNT(*) FROM character_skills WHERE character_id=71 AND mode='pve' AND page_index=0 AND skill_id=1 AND extra_values=X'0908'"));
        Assert.Equal(1, fixture.Scalar("SELECT COUNT(*) FROM character_skills WHERE character_id=71 AND mode='pve' AND page_index=0 AND skill_id=257 AND extra_values=X'0004'"));
        await Dispatch(fixture, 0x014b, [1, 1, 1, 0], 8);
        Assert.True(outbound.Messages.OfType<CustomizeSkillCommandsResponse>().Last().Success);
        Assert.Equal(1, fixture.Scalar("SELECT COUNT(*) FROM character_skills WHERE character_id=71 AND mode='pve' AND page_index=0 AND skill_id=257 AND extra_values IS NULL"));
    }

    [Fact]
    public async Task A_late_storage_error_rolls_back_the_batch_and_the_retry_can_commit()
    {
        await using var fixture = CreateFixture(out var outbound);
        await fixture.SeedAsync();
        fixture.Sql("""
            INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level) VALUES(71,'pve',0,8,2,1);
            CREATE TRIGGER refuse_command BEFORE UPDATE OF extra_values ON character_skills WHEN NEW.skill_id=2
            BEGIN SELECT RAISE(ABORT,'test customization rollback'); END;
            """);
        byte[] batch = [2, 1, 0, 1, 8, 2, 0, 1, 4];

        await Assert.ThrowsAsync<SqliteException>(() => Dispatch(fixture, 0x014b, batch, 1).AsTask());
        Assert.Empty(outbound.Messages);
        Assert.Equal(1, fixture.Scalar("SELECT COUNT(*) FROM character_skills WHERE character_id=71 AND mode='pve' AND page_index=0 AND skill_id=1 AND extra_values=X'0908'"));

        fixture.Sql("DROP TRIGGER refuse_command");
        await Dispatch(fixture, 0x014b, batch, 2);
        Assert.True(Assert.IsType<CustomizeSkillCommandsResponse>(Assert.Single(outbound.Messages)).Success);
        Assert.Equal(2, fixture.Scalar("SELECT COUNT(*) FROM character_skills WHERE character_id=71 AND mode='pve' AND page_index=0 AND extra_values IN (X'08',X'04')"));
    }

    [Fact]
    public async Task Two_queued_operations_preserve_order_and_stale_frames_cannot_change_the_result()
    {
        await using var fixture = CreateFixture(out var outbound);
        await fixture.SeedAsync();

        var connection = Connection(fixture);
        var set = Dispatch(fixture, 0x014b, [1, 1, 0, 1, 8], 1, connection: connection).AsTask();
        var reset = Dispatch(fixture, 0x014c, [], 2, connection: connection).AsTask();
        await Task.WhenAll(set, reset);
        await Dispatch(fixture, 0x014b, [1, 1, 0, 1, 4], 1, fresh: false);
        await Dispatch(fixture, 0x014c, [], 2, fresh: false);

        Assert.Collection(outbound.Messages,
            first => Assert.True(Assert.IsType<CustomizeSkillCommandsResponse>(first).Success),
            second => Assert.True(Assert.IsType<ResetSkillCommandsResponse>(second).Success));
        Assert.Equal(1, fixture.Scalar("SELECT COUNT(*) FROM character_skills WHERE character_id=71 AND mode='pve' AND page_index=0 AND extra_values IS NULL"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("02")]
    [InlineData("0101000208")]
    [InlineData("0000")]
    [InlineData("010100010800000000")]
    public void Customization_requires_the_exact_count_and_lengths(string hex)
    {
        Assert.Throws<InvalidDataException>(() =>
            new CustomizeSkillCommandsDecoder().Decode(GameMessageMetadata.Empty, Convert.FromHexString(hex)));
    }

    [Fact]
    public void Zero_records_is_a_noop_and_reset_requires_an_empty_body()
    {
        var change = Assert.IsType<CustomizeSkillCommandsRequest>(
            new CustomizeSkillCommandsDecoder().Decode(GameMessageMetadata.Empty, [0]));
        Assert.Empty(change.Changes);
        Assert.IsType<ResetSkillCommandsRequest>(new ResetSkillCommandsDecoder().Decode(GameMessageMetadata.Empty, []));
        Assert.Throws<InvalidDataException>(() => new ResetSkillCommandsDecoder().Decode(GameMessageMetadata.Empty, [0]));
    }

    private static LearningFixture CreateFixture(out RecordedOutbound outbound, SkillGroup group = SkillGroup.Pve)
    {
        RecordedOutbound? recorder = null;
        var fixture = new LearningFixture(skillGroup: group, configure: services =>
        {
            new ProtocolModule().ConfigureServices(services, new ConfigurationBuilder().Build());
            recorder = RecordedOutbound.AddTo(services);
        });
        outbound = recorder ?? throw new InvalidOperationException("Outbound recorder was not installed.");
        return fixture;
    }

    private static ValueTask Dispatch(LearningFixture fixture, ushort opcode, byte[] body, ushort sequence,
        bool fresh = true, NetworkConnectionContext? connection = null)
    {
        var metadata = new GameMessageMetadata(1, opcode, 0, sequence) { InboundOrdinal = sequence, SequenceIsFresh = fresh };
        var decoder = fixture.Services.GetServices<GameMessageDecoderRegistration>()
            .Single(registration => registration.Selector == 1 && registration.Type == opcode);
        var request = ((IGameMessageDecoder)fixture.Services.GetRequiredService(decoder.DecoderType))
            .Decode(metadata.WithRawBody(body), body);
        Assert.NotNull(request);
        return fixture.Services.GetRequiredService<INetworkMessageDispatcher>()
            .DispatchAsync(new(connection ?? Connection(fixture)), request, default);
    }

    private static NetworkConnectionContext Connection(LearningFixture fixture) => TestGameplay.Run(fixture.Services, () =>
    {
        var users = fixture.Services.GetRequiredService<IOnlineUserQueryDomainService>();
        Assert.True(users.TryGetByConnection(fixture.Session.ConnectionId, out var user));
        return user!.Connection;
    });
}
