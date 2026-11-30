using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.CareerChange;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Characters;

public sealed class CareerChangeIntegrationTests
{
    private const int Material = 10015553;

    [SkippableTheory]
    [InlineData(30, 1, 2660702, 0)]
    [InlineData(50, 0x11, 2660702, 85)]
    [InlineData(55, 0x11, 2660779, 0)]
    [InlineData(55, 0x11, 2660779, 130)]
    public async Task Books_consume_only_the_source_and_preserve_awakening_in_sqlite(int level, int before,
        int book, int materialCount)
    {
        using var fixture = Fixture(level, before);
        await fixture.Seed(65, book, 2);
        if (materialCount > 0) await fixture.Seed(121, Material, materialCount);

        await SendBook(fixture, 2);
        var result = Assert.Single(fixture.Sender.Messages.OfType<CareerChangeReply>()).Result;
        Assert.Equal(CareerChangeStatus.Changed, result.Status);
        Assert.Equal((before & 0xF0) | 2, Growth(fixture));
        Assert.Equal(1, fixture.Count(book));
        Assert.Equal(materialCount, fixture.Count(Material));
        Assert.Equal(350000, fixture.Gold);
        Assert.Equal(0, Count(fixture));
        var pages = await ReadSkills(fixture);
        Assert.All(pages, page => Assert.NotEmpty(page.Skills));

        var frames = fixture.Sender.Messages;
        var own = Assert.Single(frames.OfType<CurrentUserStateMessage>());
        Assert.Equal(Growth(fixture), own.Character.Identity.GrowType);
        Assert.Single(frames.OfType<SkillStateMessage>());
        Assert.Same(frames.OfType<CareerChangeReply>().Single(), frames.Last());

        await SendBook(fixture, 2);
        Assert.Equal(1, fixture.Count(book));
        Assert.Equal(materialCount, fixture.Count(Material));
        Assert.Equal(CareerChangeStatus.SameCareer, fixture.Sender.Messages.OfType<CareerChangeReply>().Last().Result.Status);
    }

    [SkippableFact]
    public async Task Learning_is_reset_in_both_modes_and_a_town_peer_receives_only_public_appearance()
    {
        using var fixture = Fixture(30, 1);
        fixture.Sql("""
            UPDATE character_pvp_skill_state SET skills_initialized=1 WHERE character_id=1;
            INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level)
                VALUES(1,'pve',0,0,65000,4),(1,'pve',1,0,65000,4),
                      (1,'pvp',0,0,65000,4),(1,'pvp',1,0,65000,4);
            INSERT INTO accounts(account_id,m_id) VALUES(2,'career-peer');
            INSERT INTO characters(character_id,account_id,name,job,level,slot_index) VALUES(3,2,'career-peer',0,30,0);
            """);
        var peer = new NetworkConnectionContext(new("career-peer"), NetworkEndpointKind.Game, 10011);
        fixture.Sender.Outbound.Connections.Add(peer);
        TestGameplay.Run(fixture.Services, () =>
        {
            var registry = fixture.Services.GetRequiredService<OnlineStateRegistry>();
            var user = registry.RegisterConnection(peer);
            registry.Authenticate(user.OnlineUserId, new(2));
            var observer = SelectedSessionIdentity.Create(new(2), new(3), peer.ConnectionId,
                registry.GetRequiredUser(user.OnlineUserId).Generation, 10011);
            registry.Select(observer);
            registry.EnterWorld(observer);
            fixture.Services.GetRequiredService<ITownAreaDomainService>().Enter(new TownAreaMember(
                observer, new TownAreaKey(1, 0, 0), new CharacterPositionState(0, 0, 0, 0, 0), true));
        });

        await SendPaid(fixture, 2);
        Assert.Equal(0, fixture.Scalar("SELECT COUNT(*) FROM character_skills WHERE character_id=1 AND skill_id=65000"));
        Assert.Equal(4, fixture.Scalar("SELECT COUNT(*) FROM (SELECT DISTINCT mode,page_index FROM character_skills WHERE character_id=1)"));
        var observed = Assert.Single(fixture.Sender.Outbound.Entries, item => item.Connection == peer);
        var appearance = Assert.IsType<CurrentUserStateMessage>(Assert.Single(observed.Messages));
        Assert.Equal(2, appearance.Character.Identity.GrowType);
    }

    [SkippableFact]
    public async Task Active_career_quest_and_wrong_book_level_leave_book_and_materials_in_place()
    {
        using var fixture = Fixture(30, 1);
        await fixture.Seed(65, 2660779, 1);
        await fixture.Seed(121, Material, 150);
        await SendBook(fixture, 2);
        Assert.Equal(CareerChangeStatus.Level, fixture.Sender.Messages.OfType<CareerChangeReply>().Last().Result.Status);
        Assert.Equal(1, fixture.Count(2660779));

        await fixture.Seed(65, 2660702, 1);
        var content = fixture.Services.GetRequiredService<IQuestContentRuleService>();
        var advancement = (await content.AllAsync(default)).First(quest => quest.JobChangeQuestCode == 2);
        fixture.Sql($"INSERT INTO character_active_quests(character_id,slot,quest_id,trigger_value) VALUES(1,0,{advancement.QuestId},7)");
        await SendBook(fixture, 2);
        Assert.Equal(CareerChangeStatus.AdvancementQuestCarried,
            fixture.Sender.Messages.OfType<CareerChangeReply>().Last().Result.Status);
        Assert.Equal((1, 150, 1), (fixture.Count(2660702), fixture.Count(Material), Growth(fixture)));
        Assert.Equal(7, fixture.Scalar("SELECT trigger_value FROM character_active_quests WHERE character_id=1"));
    }

    [SkippableFact]
    public async Task Knight_with_secondary_equipment_keeps_the_book_and_career()
    {
        using var fixture = Fixture(30, 1);
        fixture.Sql("UPDATE characters SET job=12 WHERE character_id=1;");
        await fixture.Seed(65, 2660702, 1);
        var secondary = A21InventoryLayout.ToGameSlot(new(BusinessInventorySpace.WornEquipment, 12));
        await fixture.SeedCore(secondary.Index, StackableItemCore.Create(1, 27312, 1), secondary.Space);

        await SendBook(fixture, 2);

        Assert.Equal(CareerChangeStatus.EquipmentConflict,
            Assert.Single(fixture.Sender.Messages.OfType<CareerChangeReply>()).Result.Status);
        Assert.Equal((1, 1), (Growth(fixture), fixture.Count(2660702)));
    }

    [SkippableTheory]
    [InlineData(0, true)]
    [InlineData(4, false)]
    public async Task Knight_with_a_saved_shield_must_clear_the_slot_before_changing_career(int slot, bool book)
    {
        using var fixture = Fixture(30, 1);
        fixture.Sql("UPDATE characters SET job=12 WHERE character_id=1;");
        fixture.Sql($"INSERT INTO character_knight_shield_deck(character_id,slot_index,shield_item_id) VALUES(1,{slot},113370008);");
        if (book) await fixture.Seed(65, 2660702, 1);

        await (book ? SendBook(fixture, 2) : SendPaid(fixture, 2));

        Assert.Equal(CareerChangeStatus.EquipmentConflict,
            Assert.Single(fixture.Sender.Messages.OfType<CareerChangeReply>()).Result.Status);
        Assert.Equal((1, 0, 350000), (Growth(fixture), Count(fixture), fixture.Gold));
        Assert.Equal(book ? 1 : 0, fixture.Count(2660702));
        Assert.Equal(113370008, fixture.Scalar("SELECT shield_item_id FROM character_knight_shield_deck WHERE character_id=1"));

        fixture.Sql("DELETE FROM character_knight_shield_deck WHERE character_id=1;");
        await (book ? SendBook(fixture, 2) : SendPaid(fixture, 2));

        Assert.Equal(CareerChangeStatus.Changed, fixture.Sender.Messages.OfType<CareerChangeReply>().Last().Result.Status);
        Assert.Equal((2, book ? 0 : 1, 350000), (Growth(fixture), Count(fixture), fixture.Gold));
        Assert.Equal(0, fixture.Count(2660702));
    }

    [SkippableFact]
    public async Task Duplicate_confirmation_is_serialized_and_gold_price_survives_a_fresh_read()
    {
        using var fixture = Fixture(30, 1);
        await Task.WhenAll(SendPaid(fixture, 2).AsTask(), SendPaid(fixture, 2).AsTask());
        var outcomes = fixture.Sender.Messages.OfType<CareerChangeReply>().Select(reply => reply.Result.Status).ToArray();
        Assert.Equal(new[] { CareerChangeStatus.Changed, CareerChangeStatus.SameCareer }, outcomes);
        Assert.Equal(1, Count(fixture));
        Assert.Equal(350000, fixture.Gold);

        var replyCount = fixture.Sender.Messages.OfType<CareerChangeReply>().Count();
        await SendPaid(fixture, 1, stale: true);
        Assert.Equal((2, 1, 350000), (Growth(fixture), Count(fixture), fixture.Gold));
        Assert.Equal(replyCount, fixture.Sender.Messages.OfType<CareerChangeReply>().Count());

        var roster = fixture.Services.GetRequiredService<ICharacterRosterDomainService>();
        var reloaded = await TestGameplay.RunAsync(fixture.Services,
            () => roster.LoadForSelectionAsync(fixture.Session.AccountId, 0, default).AsTask());
        Assert.Equal(new CharacterCareerChangeState(1, 30), reloaded.CareerChange);
        Assert.Equal(2, reloaded.Identity.GrowType);

        await SendPaid(fixture, 1);
        Assert.Equal(249887, fixture.Gold);
        Assert.Equal(2, Count(fixture));
        Assert.Equal(1, Growth(fixture));
        fixture.Sql("UPDATE character_stats SET carried_gold=1 WHERE character_id=1;");
        await SendPaid(fixture, 2);
        Assert.Equal(CareerChangeStatus.InsufficientGold, fixture.Sender.Messages.OfType<CareerChangeReply>().Last().Result.Status);
        Assert.Equal((1, 2, 1), (Growth(fixture), Count(fixture), fixture.Gold));
    }

    [SkippableTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Late_skill_failure_rolls_back_the_payment_and_career(bool book)
    {
        using var fixture = Fixture(30, 1);
        await fixture.Seed(65, 2660702, 2);
        await fixture.Seed(121, Material, 90);
        fixture.Sql("UPDATE characters SET paid_career_changes=1 WHERE character_id=1; "
            + "CREATE TRIGGER reject_career_skill BEFORE INSERT ON character_skills "
            + "BEGIN SELECT RAISE(ABORT,'failed career skill insert'); END;");
        await Assert.ThrowsAsync<SqliteException>(() => (book ? SendBook(fixture, 2) : SendPaid(fixture, 2)).AsTask());
        Assert.Equal((1, 1, 350000), (Growth(fixture), Count(fixture), fixture.Gold));
        Assert.Equal(2, fixture.Count(2660702));
        Assert.Equal(90, fixture.Count(Material));
        Assert.Empty(fixture.Sender.Messages.OfType<CareerChangeReply>());
    }

    [SkippableFact]
    public async Task Missing_book_preserves_assets_and_past_level_blocks_only_gold_change()
    {
        using var fixture = Fixture(30, 1);
        await fixture.Seed(121, Material, 84);
        await SendBook(fixture, 2);
        Assert.Equal(CareerChangeStatus.SourceMissing, fixture.Sender.Messages.OfType<CareerChangeReply>().Last().Result.Status);
        Assert.Equal(84, fixture.Count(Material));
        Assert.Equal(0, fixture.Count(2660702));
        Assert.Equal(1, Growth(fixture));

        fixture.Sql("UPDATE characters SET highest_level=50 WHERE character_id=1;");
        await SendPaid(fixture, 2);
        Assert.Equal(CareerChangeStatus.Level, fixture.Sender.Messages.OfType<CareerChangeReply>().Last().Result.Status);
        Assert.Equal((1, 0, 350000), (Growth(fixture), Count(fixture), fixture.Gold));
        await fixture.Seed(65, 2660702, 1);
        await SendBook(fixture, 2);
        Assert.Equal(2, Growth(fixture));
        Assert.Equal(0, fixture.Count(2660702));
        Assert.Equal(84, fixture.Count(Material));
    }

    private static ShopFixture Fixture(int level, int growType)
    {
        Skip.If(new PvfContentOptions().ResolveArchivePath() is null, "PVF_ARCHIVE_PATH is not available.");
        var fixture = new ShopFixture(services =>
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>(), useArchive: true);
        fixture.Sql($"UPDATE characters SET job=0,level={level},grow_type={growType} WHERE character_id=1; "
            + "UPDATE character_stats SET carried_gold=350000 WHERE character_id=1; "
            + "UPDATE characters SET delete_flag=1 WHERE character_id=2;");
        fixture.Sql("""
            INSERT INTO character_condition(character_id,pc_room_state) VALUES(1,0);
            INSERT INTO character_pvp_record(character_id) VALUES(1);
            INSERT INTO character_pvp_skill_state(character_id) VALUES(1);
            INSERT INTO character_settings(character_id) VALUES(1);
            INSERT INTO character_expert_job(character_id) VALUES(1);
            """);
        return fixture;
    }

    private static int Growth(ShopFixture fixture) => fixture.Scalar("SELECT grow_type FROM characters WHERE character_id=1");
    private static int Count(ShopFixture fixture) => fixture.Scalar("SELECT paid_career_changes FROM characters WHERE character_id=1");

    private static async Task<IReadOnlyList<CharacterSkillPageState>> ReadSkills(ShopFixture fixture) =>
        (await TestGameplay.RunAsync(fixture.Services, () => fixture.Services
            .GetRequiredService<ICharacterSkillStateDomainService>().ReadAsync(fixture.Session.CharacterId, default).AsTask()))!.Pages;

    private static ValueTask SendBook(ShopFixture fixture, byte growType)
    {
        var body = new byte[3];
        BinaryPrimitives.WriteUInt16LittleEndian(body, 65);
        body[2] = growType;
        return Send(fixture, 0x01F7, body);
    }

    private static ValueTask SendPaid(ShopFixture fixture, byte growType, bool stale = false)
    {
        var body = new byte[15];
        body[^1] = growType;
        return Send(fixture, 0x0310, body, stale);
    }

    private static ValueTask Send(ShopFixture fixture, ushort type, byte[] body, bool stale = false)
    {
        var registration = fixture.Services.GetServices<GameMessageDecoderRegistration>()
            .Single(value => value.Selector == 1 && value.Type == type);
        var decoder = (IGameMessageDecoder)fixture.Services.GetRequiredService(registration.DecoderType);
        var metadata = new GameMessageMetadata(1, type, 0, 0);
        if (stale) metadata = metadata with { InboundOrdinal = 3, SequenceIsFresh = false };
        var message = Assert.IsAssignableFrom<ICareerChangeRequest>(decoder.Decode(metadata, body));
        return fixture.Services.GetRequiredService<INetworkMessageDispatcher>()
            .DispatchAsync(new(fixture.Connection), message, default);
    }
}
