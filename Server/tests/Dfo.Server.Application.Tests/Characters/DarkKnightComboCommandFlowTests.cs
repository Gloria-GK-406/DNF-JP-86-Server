using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Characters;

public sealed class DarkKnightComboCommandFlowTests
{
    [Fact]
    public async Task Ordered_combo_edits_merge_on_the_active_page_and_survive_reselection()
    {
        using var fixture = Create();
        var firstSequence = EffectRequestTransport.FreshSequence(fixture);
        await Send(fixture, 0x01FD, "0003760002020008007700010300", firstSequence);
        await Send(fixture, 0x01FD, "000176000208000200");
        await Send(fixture, 0x01FD, "00017800010800");
        await Send(fixture, 0x01FD, "0001770000");

        await Send(fixture, 0x01FD, "00017600010800", firstSequence);
        Assert.Empty(fixture.Sender.Messages);
        await Send(fixture, 0x0104, "00");
        var switchType = BinaryPrimitives.ReadUInt16LittleEndian(Assert.Single(fixture.Sender.Outbound.Frames).AsSpan(1));
        Assert.Equal(0x0104, switchType);
        await Send(fixture, 0x01FD, "01017700010300");
        Assert.Single(fixture.Sender.Messages);

        fixture.InTransaction(() =>
        {
            fixture.Services.GetRequiredService<ICharacterContainerDomainService>().Clear(fixture.Session.CharacterId);
            Assert.True(fixture.Services.GetRequiredService<ISelectedSessionDomainService>().ReleaseExact(fixture.Session));
            return true;
        });
        fixture.Select(1);
        var entries = fixture.Services.GetRequiredService<ICharacterEntryStateDomainService>();
        var state = await entries.LoadAsync(fixture.Session.AccountId, fixture.Session.CharacterId, default);
        Assert.Collection(state.Skills.DarkKnightCombos!,
            page => Assert.Equal(Convert.FromHexString("000376000102007700007800010800"), page.EncodedBody),
            page => Assert.Equal(Convert.FromHexString("01027600007700010300"), page.EncodedBody));
    }

    [Fact]
    public async Task Extension_reset_preserves_skills_and_other_slots_and_projects_before_continuing()
    {
        using var fixture = Create();
        var sequence = EffectRequestTransport.FreshSequence(fixture);
        await Send(fixture, 0x01FF, "00", sequence);

        var frames = Assert.Single(fixture.Sender.Batches).Frames;
        Assert.Collection(frames,
            frame =>
            {
                Assert.Equal((byte)0, frame[0]);
                Assert.Equal(0x0013, BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)));
                Assert.Equal(Convert.FromHexString("41010400080001009604000100970200020209089B03000100000001CA0300010000000000"),
                    frame[15..]);
            },
            frame => AssertReply(frame, [1]));

        Assert.Equal(151, Slot(fixture, 0, 2));
        Assert.Equal(155, Slot(fixture, 0, 3));
        Assert.Equal(0, Slot(fixture, 0, 8));
        Assert.Equal(150, Slot(fixture, 0, 4));
        Assert.Equal(202, Slot(fixture, 1, 3));
        Assert.Equal(1, fixture.Scalar("SELECT count(*) FROM character_dark_knight_combo_skill_pages"));
        fixture.Sql("UPDATE character_skills SET slot=199 WHERE character_id=1 AND page_index=0 AND skill_id=2");

        await Send(fixture, 0x01FF, "00", sequence);
        Assert.Single(fixture.Sender.Batches);
        Assert.Equal(199, Slot(fixture, 0, 2));
        fixture.Sql("UPDATE character_skills SET slot=151 WHERE character_id=1 AND page_index=0 AND skill_id=2");

        await Send(fixture, 0x01FF, "00");
        AssertReply(Assert.Single(fixture.Sender.Batches.Last().Frames), [1]);
    }

    [Fact]
    public async Task Full_destination_range_refuses_reset_without_moving_the_first_occupant()
    {
        using var fixture = Create();
        fixture.Sql("""
            UPDATE character_skills SET slot=200 WHERE character_id=1 AND page_index=0 AND skill_id=3;
            WITH RECURSIVE slots(slot) AS (
                SELECT 152 UNION ALL SELECT slot+1 FROM slots WHERE slot<197
            )
            INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level,extra_values)
            SELECT 1,'pve',0,slot,300+slot,1,X'' FROM slots;
            """);

        await Send(fixture, 0x01FF, "00");

        Assert.Equal(198, Slot(fixture, 0, 2));
        Assert.Equal(200, Slot(fixture, 0, 3));
        AssertReply(Assert.Single(Assert.Single(fixture.Sender.Batches).Frames), [0, 3]);
    }

    [Fact]
    public async Task Failed_second_move_rolls_back_the_first_and_sends_no_success()
    {
        using var fixture = Create();
        fixture.Sql("""
            UPDATE character_skills SET slot=200 WHERE character_id=1 AND page_index=0 AND skill_id=3;
            CREATE TRIGGER fail_second_extension_move BEFORE UPDATE OF slot ON character_skills
            WHEN OLD.page_index=0 AND OLD.skill_id=3
            BEGIN SELECT RAISE(ABORT, 'second extension move'); END;
            """);

        await Assert.ThrowsAsync<SqliteException>(() => Send(fixture, 0x01FF, "00").AsTask());

        Assert.Equal(198, Slot(fixture, 0, 2));
        Assert.Equal(200, Slot(fixture, 0, 3));
        Assert.Empty(fixture.Sender.Batches);
        Assert.Empty(fixture.Sender.Messages);
    }

    [Theory]
    [InlineData("wrong-job", "00017600010200", "00")]
    [InlineData("wrong-scene", "00017600010200", "00")]
    [InlineData("inactive-page", "01017600010300", "01")]
    [InlineData("locked-page", "01017600010300", "01")]
    public async Task Scope_refusals_keep_combo_and_shortcut_state(string scope, string comboBody, string resetBody)
    {
        using var fixture = Create();
        if (scope == "wrong-job")
            fixture.Sql("""
                UPDATE characters SET job=12 WHERE character_id=1;
                DELETE FROM character_dark_knight_combo_skill_pages WHERE character_id=1;
                """);
        if (scope == "wrong-scene")
            TestGameplay.Run(fixture.Services, () =>
                fixture.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().LeaveTown(
                    fixture.Session, TownAreaDepartureReason.DungeonSelection));
        if (scope == "locked-page")
            fixture.Sql("DELETE FROM character_skill_builds WHERE character_id=1 AND build_id=1");

        await Send(fixture, 0x01FD, comboBody);
        Assert.Empty(fixture.Sender.Messages);
        await Send(fixture, 0x01FF, resetBody);

        AssertReply(Assert.Single(Assert.Single(fixture.Sender.Batches).Frames), [0, 3]);
        Assert.Equal(198, Slot(fixture, 0, 2));
        Assert.Equal(202, Slot(fixture, 1, 3));
        Assert.Equal(scope == "wrong-job" ? 0 : 1,
            fixture.Scalar("SELECT count(*) FROM character_dark_knight_combo_skill_pages WHERE hex(body)='01017600010300'"));
        Assert.Equal(0, fixture.Scalar("SELECT count(*) FROM character_dark_knight_combo_skill_pages WHERE page_index=0"));
    }

    [Theory]
    [InlineData("00017500010200")]
    [InlineData("0001760001FF00")]
    [InlineData("000276000102007700010200")]
    public async Task Invalid_roots_unlearned_skills_and_duplicate_children_do_not_create_a_page(string body)
    {
        using var fixture = Create();
        await Send(fixture, 0x01FD, body);
        Assert.Equal(0, fixture.Scalar("SELECT count(*) FROM character_dark_knight_combo_skill_pages WHERE page_index=0"));
        Assert.Empty(fixture.Sender.Messages);
    }

    private static void AssertReply(byte[] frame, byte[] body)
    {
        Assert.Equal((byte)1, frame[0]);
        Assert.Equal(0x01FF, BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)));
        Assert.Equal(body, frame[15..]);
    }

    private static int Slot(ShopFixture fixture, int page, int skill) =>
        fixture.Scalar($"SELECT slot FROM character_skills WHERE character_id=1 AND page_index={page} AND skill_id={skill}");

    private static ValueTask Send(ShopFixture fixture, ushort type, string body, ushort? sequence = null) =>
        EffectRequestTransport.SendRaw(fixture,
            new(1, type, 0, sequence ?? EffectRequestTransport.FreshSequence(fixture)), Convert.FromHexString(body));

    private static ShopFixture Create()
    {
        var fixture = new ShopFixture(questProtocol: true,
            configure: services => services.AddSingleton<ISkillRuleDefinitionSource, ComboSkills>());
        fixture.Sql("""
            UPDATE characters SET job=9 WHERE character_id=1;
            INSERT INTO character_skill_builds VALUES(1,0,1),(1,1,1);
            INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level,extra_values)
            VALUES(1,'pve',0,198,2,2,X'0908'),(1,'pve',0,155,3,1,X''),(1,'pve',0,150,4,1,X''),
                  (1,'pve',0,0,8,1,X''),(1,'pve',1,202,3,1,X'');
            INSERT INTO character_dark_knight_combo_skill_pages VALUES(1,1,X'01017600010300');
            INSERT INTO character_condition(character_id,pc_room_state) VALUES(1,0);
            INSERT INTO character_pvp_record(character_id) VALUES(1);
            INSERT INTO character_pvp_skill_state(character_id) VALUES(1);
            INSERT INTO character_settings(character_id) VALUES(1);
            INSERT INTO character_expert_job(character_id) VALUES(1);
            """);
        return fixture;
    }

    private sealed class ComboSkills : ISkillRuleDefinitionSource
    {
        public SkillRuleCatalog Get(byte job) =>
            new(new[] { 2, 3, 4, 8 }.ToDictionary(id => id, LearningContent.Definition),
                [], [(1, 100)], new HashSet<Dfo.Server.Data.Characters.CharacterCareer> { new(job) });
    }
}
