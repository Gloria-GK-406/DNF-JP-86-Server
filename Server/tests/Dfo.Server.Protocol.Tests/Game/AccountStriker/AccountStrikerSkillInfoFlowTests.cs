using System.Buffers.Binary;
using Dfo.Server.Abstractions.Hosting;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure;
using Dfo.Server.Networking;
using Dfo.Server.Networking.Framing;
using Dfo.Server.Networking.Runtime;
using Dfo.Server.Persistence;
using Dfo.Server.Persistence.Database;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Tests.Game.AccountStriker;

public sealed class AccountStrikerSkillInfoFlowTests
{
    [Fact]
    public async Task Guild_volunteer_rental_debits_once_survives_a_session_and_is_invalidated_on_withdrawal()
    {
        await using var server = new ServerFixture();
        await server.SeedGuildAsync();
        var leader = server.Connect("leader", account: 1, character: 11);
        var volunteer = server.Connect("volunteer", account: 2, character: 28);
        var outsider = server.Connect("outsider", account: 3, character: 31);

        Assert.Equal(new byte[] { 0, 0x22 }, await server.GuildCommandAsync(volunteer, 0x02F8, [4, 0, 0, 0]));
        Assert.Equal(new byte[] { 1 }, await server.GuildCommandAsync(leader, 0x02F8, [4, 0, 0, 0]));
        Assert.Equal(9000, await server.ReadNumberAsync("SELECT gm_points FROM guilds WHERE guild_id=1"));
        Assert.Equal(new byte[] { 1 }, await server.GuildCommandAsync(volunteer, 0x02FE, []));
        Assert.Equal(new byte[] { 0, 0x22 }, await server.GuildCommandAsync(volunteer, 0x02FE, []));
        Assert.Equal(100, await server.ReadNumberAsync("SELECT remaining_rents FROM guild_volunteers"));
        Assert.Equal(new byte[] { 0, 0x22 },
            await server.GuildCommandAsync(outsider, 0x0302, [1, 0, 0, 0, 28, 0, 0, 0]));
        Assert.Equal(new byte[] { 0, 0x22 },
            await server.GuildCommandAsync(leader, 0x0302, [11, 0, 0, 0, 28, 0, 0, 0]));
        await server.ExecuteSqlAsync("""
            INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level)
            VALUES(28,'pve',0,256,12345,1),(28,'pve',0,4,70000,1);
            """);
        var actor = Assert.Single((await server.GuildVolunteersAsync(leader)).Actors);
        Assert.Equal(new uint[] { 44, 70000, 12345 }, actor.Appearance.SkillPage.Skills.Select(skill => skill.SkillId));

        var detail = await server.GuildCommandAsync(leader, 0x0302, [1, 0, 0, 0, 28, 0, 0, 0]);
        Assert.Equal(new byte[] { 1, 11, 0, 28, 0, 0, 0 }, detail[..7]);
        Assert.Equal(15u, BinaryPrimitives.ReadUInt32LittleEndian(detail.AsSpan(7)));
        Assert.Equal("other-candidate"u8.ToArray(), detail[11..26]);
        Assert.Equal(new byte[] { 80, 4, 17, 44, 0 }, detail[26..31]);
        Assert.Equal(140, detail.Length);
        Assert.Equal(88u, BinaryPrimitives.ReadUInt32LittleEndian(detail.AsSpan(31)));
        const int equipmentOffset = 31 + sizeof(uint) + 88;
        Assert.Equal(new byte[5], detail[equipmentOffset..(equipmentOffset + 5)]); // Empty equipment list and title.
        Assert.Equal(1, detail[equipmentOffset + 5]);
        Assert.Equal(new byte[] { 3, 44, 0, 5 }, detail[(equipmentOffset + 7)..(equipmentOffset + 11)]);
        Assert.Equal(100, detail[^1]);
        Assert.Equal(new byte[] { 0, 0x22 },
            await server.GuildCommandAsync(leader, 0x0300, [28, 0, 0, 0, 43, 0, 0, 0]));
        Assert.Equal(new byte[] { 0, 0x22 },
            await server.GuildCommandAsync(leader, 0x0300, [28, 0, 0, 0, 46, 0, 0, 0]));
        Assert.Equal(1, (await server.GuildCommandAsync(leader, 0x0300, [28, 0, 0, 0, 44, 0, 0, 0]))[0]);
        Assert.Equal(1, (await server.GuildCommandAsync(leader, 0x0300, [28, 0, 0, 0, 44, 0, 0, 0]))[0]);
        Assert.Equal(25_000, await server.ReadNumberAsync("SELECT carried_gold FROM character_stats WHERE character_id=11"));
        Assert.Equal(99, await server.ReadNumberAsync("SELECT remaining_rents FROM guild_volunteers"));
        Assert.Equal(25, await server.ReadNumberAsync("SELECT remaining_uses FROM guild_volunteer_rentals"));

        server.Disconnect(leader);
        var next = server.Connect("leader-reconnect", account: 1, character: 11);
        var view = await server.GuildVolunteersAsync(next);
        Assert.Equal(44, Assert.Single(view.Leases).Skill);
        Assert.Equal(new byte[] { 0, 0x22 }, await server.GuildCommandAsync(next, 0x0303, []));
        Assert.Equal(25, await server.ReadNumberAsync("SELECT remaining_uses FROM guild_volunteer_rentals"));

        var run = server.PutRun(next.CharacterId, dungeonId: 200, mapId: 800);
        Assert.Equal(new byte[] { 0, 0x22 }, await server.GuildCommandAsync(next, 0x0303, []));
        server.CurrentRun = run with { Layout = run.Layout with { DungeonId = 150 }, CurrentRoomMapId = 17073 };
        Assert.Equal(new byte[] { 0, 0x22 }, await server.GuildCommandAsync(next, 0x0303, []));
        run = server.PutRun(next.CharacterId, dungeonId: 150, mapId: 800);
        server.CurrentRun = run with { Layout = run.Layout with { IsPractice = true } };
        Assert.Equal(new byte[] { 0, 0x22 }, await server.GuildCommandAsync(next, 0x0303, []));
        server.CurrentRun = run with { ReadyParticipants = new HashSet<CharacterId>() };
        Assert.Equal(new byte[] { 0, 0x22 }, await server.GuildCommandAsync(next, 0x0303, []));
        server.CurrentRun = run;
        Assert.Equal(new byte[] { 1, 24 }, await server.GuildCommandAsync(next, 0x0303, []));
        Assert.Equal(new byte[] { 0, 0x22 }, await server.GuildCommandAsync(next, 0x0303, []));
        Assert.Equal(24, await server.ReadNumberAsync("SELECT remaining_uses FROM guild_volunteer_rentals"));
        Assert.Equal(new byte[] { 0, 0x22 }, await server.GuildCommandAsync(next, 0x0301, []));
        server.CurrentRun = null;

        Assert.Equal(new byte[] { 1 }, await server.GuildCommandAsync(next, 0x0301, []));
        Assert.Empty((await server.GuildVolunteersAsync(next)).Leases);
        var afterCancel = await server.GuildCommandAsync(next, 0x0302, [1, 0, 0, 0, 28, 0, 0, 0]);
        Assert.Equal(detail[..^1], afterCancel[..^1]);
        Assert.Equal(99, afterCancel[^1]);
        Assert.Equal(99, await server.ReadNumberAsync("SELECT remaining_rents FROM guild_volunteers"));
        Assert.Equal(25_000, await server.ReadNumberAsync("SELECT carried_gold FROM character_stats WHERE character_id=11"));
        Assert.Equal(1, (await server.GuildCommandAsync(next, 0x0300, [28, 0, 0, 0, 45, 0, 0, 0]))[0]);
        Assert.Equal(45, await server.ReadNumberAsync("SELECT skill_id FROM guild_volunteer_rentals"));
        Assert.Equal(new byte[] { 1, 0, 28, 0, 0, 0 }, await server.GuildCommandAsync(volunteer, 0x02FF, [0, 0, 0, 0]));
        view = await server.GuildVolunteersAsync(next);
        Assert.Empty(view.Actors);
        Assert.Empty(view.Leases);
        Assert.Equal(0, await server.ReadNumberAsync("SELECT COUNT(*) FROM guild_volunteer_rentals"));
    }

    [Theory]
    [InlineData(DungeonParticipationMode.BossTower)]
    [InlineData(DungeonParticipationMode.IllusionTower)]
    public async Task Tower_occupancy_blocks_guild_volunteer_mutations(DungeonParticipationMode mode)
    {
        await using var server = new ServerFixture();
        await server.SeedGuildAsync();
        var leader = server.Connect("leader", account: 1, character: 11);
        var volunteer = server.Connect("volunteer", account: 2, character: 28);
        var tower = new DungeonParticipationOwner(mode, Guid.NewGuid());
        var refused = new byte[] { 0, 0x22 };
        var rent = new byte[] { 28, 0, 0, 0, 44, 0, 0, 0 };

        Assert.Equal(new byte[] { 1 }, await server.GuildCommandAsync(leader, 0x02F8, [4, 0, 0, 0]));
        server.TowerOccupancy.Add(volunteer.CharacterId, tower);
        Assert.Equal(refused, await server.GuildCommandAsync(volunteer, 0x02FE, []));
        server.TowerOccupancy.Clear();
        Assert.Equal(new byte[] { 1 }, await server.GuildCommandAsync(volunteer, 0x02FE, []));

        server.TowerOccupancy.Add(leader.CharacterId, tower);
        Assert.Equal(refused, await server.GuildCommandAsync(leader, 0x0300, rent));
        Assert.Equal(50_000, await server.ReadNumberAsync("SELECT carried_gold FROM character_stats WHERE character_id=11"));
        server.TowerOccupancy.Clear();
        Assert.Equal(1, (await server.GuildCommandAsync(leader, 0x0300, rent))[0]);

        server.TowerOccupancy.Add(leader.CharacterId, tower);
        Assert.Equal(refused, await server.GuildCommandAsync(leader, 0x0301, []));
        Assert.Equal(refused, await server.GuildCommandAsync(leader, 0x02FF, [28, 0, 0, 0]));
        Assert.Equal(25, await server.ReadNumberAsync("SELECT remaining_uses FROM guild_volunteer_rentals"));
    }

    [Fact]
    public async Task Expired_entitlement_cannot_resurrect_a_lease_after_purchase()
    {
        await using var server = new ServerFixture();
        await server.SeedGuildAsync();
        var leader = server.Connect("leader", account: 1, character: 11);
        var volunteer = server.Connect("volunteer", account: 2, character: 28);
        Assert.Equal(new byte[] { 1 }, await server.GuildCommandAsync(leader, 0x02F8, [4, 0, 0, 0]));
        Assert.Equal(new byte[] { 1 }, await server.GuildCommandAsync(volunteer, 0x02FE, []));
        Assert.Equal(1, (await server.GuildCommandAsync(leader, 0x0300, [28, 0, 0, 0, 44, 0, 0, 0]))[0]);
        await server.ExecuteSqlAsync("UPDATE guild_contents SET expires_at=1 WHERE kind=2");
        server.PutRun(leader.CharacterId, dungeonId: 150, mapId: 800);
        Assert.Equal(new byte[] { 0, 0x22 }, await server.GuildCommandAsync(leader, 0x0303, []));
        Assert.Equal(25, await server.ReadNumberAsync("SELECT remaining_uses FROM guild_volunteer_rentals"));

        server.CurrentRun = null;
        Assert.Equal(new byte[] { 1 }, await server.GuildCommandAsync(leader, 0x02F8, [4, 0, 0, 0]));
        Assert.Empty((await server.GuildVolunteersAsync(leader)).Actors);
        Assert.Equal(0, await server.ReadNumberAsync("SELECT COUNT(*) FROM guild_volunteer_rentals"));
    }

    [Fact]
    public async Task Roster_position_selects_the_offline_characters_active_pve_build_after_reconnect()
    {
        await using var server = new ServerFixture();
        var first = server.Connect("first", account: 1, character: 11);
        await server.QueryAsync(first.ConnectionId, [1, 0]);
        Assert.Equal(new byte[] { 1, 1, 0, 3, 0x12, 2, 4, 0x34, 0x12, 0, 5, 0x35, 0x12, 7 },
            server.Reply(first.ConnectionId));

        server.Disconnect(first);
        await server.ExecuteSqlAsync("UPDATE characters SET active_skill_build=0 WHERE character_id=19");
        var reconnect = server.Connect("reconnect", account: 1, character: 11);
        await server.QueryAsync(reconnect.ConnectionId, [1, 0]);
        Assert.Equal(new byte[] { 1, 1, 0, 3, 0x12, 1, 2, 91, 0, 3 },
            server.Reply(reconnect.ConnectionId));

        await server.ExecuteSqlAsync("UPDATE characters SET delete_flag=1 WHERE character_id=19");
        await server.QueryAsync(reconnect.ConnectionId, [1, 0]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(reconnect.ConnectionId));
    }

    [Fact]
    public async Task Parallel_requests_stay_on_their_own_accounts_and_stale_requests_are_dropped()
    {
        await using var server = new ServerFixture();
        var first = server.Connect("first", account: 1, character: 11);
        var other = server.Connect("other", account: 2, character: 21);

        await Task.WhenAll(server.QueryAsync(first.ConnectionId, [1, 0]), server.QueryAsync(other.ConnectionId, [1, 0]));
        Assert.Equal(new byte[] { 1, 1, 0, 3, 0x12, 2, 4, 0x34, 0x12, 0, 5, 0x35, 0x12, 7 },
            server.Reply(first.ConnectionId, clear: false));
        Assert.Equal(new byte[] { 1, 1, 0, 4, 0x11, 1, 3, 44, 0, 5 },
            server.Reply(other.ConnectionId));

        await server.QueryAsync(first.ConnectionId, [1, 0], fresh: false);
        Assert.Empty(server.Output.Entries);
    }

    [Fact]
    public async Task Malformed_self_out_of_bounds_and_unselected_requests_return_only_the_failure_envelope()
    {
        await using var server = new ServerFixture();
        var requester = server.Connect("first", account: 1, character: 11);
        byte[][] rejectedBodies = [[], [1], [1, 0, 0], [0, 0], [1, 1], [9, 0]];
        foreach (var body in rejectedBodies)
        {
            await server.QueryAsync(requester.ConnectionId, body);
            Assert.Equal(new byte[] { 0, 0 }, server.Reply(requester.ConnectionId));
        }

        var unselected = new NetworkConnectionId("unselected");
        await server.QueryAsync(unselected, [1, 0]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(unselected));
    }

    [Theory]
    [InlineData(0x12)]
    [InlineData(0x02)]
    public async Task Selection_projects_a_named_striker_persists_for_reentry_and_clears_explicitly(byte packedGrowType)
    {
        await using var server = new ServerFixture(minimumSupportLevel: 50);
        await server.ExecuteSqlAsync($"UPDATE characters SET level=70, grow_type={packedGrowType} WHERE character_id=19");
        var first = server.Connect("first", account: 1, character: 11);
        await server.SelectAsync(first.ConnectionId, [1, 0x35, 0x12]);
        var tag = server.Reply(first.ConnectionId, expectedType: 0x019F);
        Assert.Equal(new byte[] { 1, 0, 11, 0, 9, 0, 0, 0 }, tag[..8]);
        Assert.Equal("candidate", System.Text.Encoding.ASCII.GetString(tag.AsSpan(8, 9)));
        Assert.Equal(0x1235, BinaryPrimitives.ReadUInt16LittleEndian(tag.AsSpan(20)));
        Assert.Equal(88, BinaryPrimitives.ReadInt32LittleEndian(tag.AsSpan(22)));
        Assert.Equal(new byte[] { 0x6F, 0, 0, 0, 0 }, tag[^5..]);

        await server.SelectAsync(first.ConnectionId, [1, 0x34, 0x12]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(first.ConnectionId, expectedType: 0x01E8));

        await server.SelectAsync(first.ConnectionId, [0, 0x35, 0x12]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(first.ConnectionId, expectedType: 0x01E8));

        await server.ExecuteSqlAsync("""
            INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level)
            VALUES(19,'pve',1,6,99,1);
            """);
        await server.SelectAsync(first.ConnectionId, [1, 99, 0]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(first.ConnectionId, expectedType: 0x01E8));

        await server.ExecuteSqlAsync("UPDATE characters SET level=49 WHERE character_id=19");
        await server.SelectAsync(first.ConnectionId, [1, 0x35, 0x12]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(first.ConnectionId, expectedType: 0x01E8));
        await server.ExecuteSqlAsync("UPDATE characters SET level=70 WHERE character_id=19");
        Assert.Equal(0x1235, await server.ReadSelectedSkillAsync());

        server.Disconnect(first);
        var next = server.Connect("second", account: 1, character: 11);
        var projected = await server.ReadProjectionAsync();
        Assert.Equal(0x1235, Assert.Single(projected).SkillId);

        await server.ExecuteSqlAsync("UPDATE characters SET active_skill_build=0 WHERE character_id=19");
        Assert.Empty(await server.ReadProjectionAsync());

        await server.SelectAsync(next.ConnectionId, [1, 91, 0]);
        Assert.NotEmpty(server.Reply(next.ConnectionId, expectedType: 0x019F));
        Assert.Equal(91, await server.ReadSelectedSkillAsync());

        await server.SelectAsync(next.ConnectionId, [0, 0, 0]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(next.ConnectionId, expectedType: 0x019F));
        Assert.Null(await server.ReadSelectedSkillAsync());
    }

    [Fact]
    public async Task Default_avatars_fill_only_empty_slots_in_the_support_projection()
    {
        await using var server = new ServerFixture(withSupportEquipment: true);
        var player = server.Connect("first", account: 1, character: 11);
        await server.SelectAsync(player.ConnectionId, [1, 0x35, 0x12]);
        var body = server.Reply(player.ConnectionId, expectedType: 0x019F);
        Assert.Equal(2, body[114]); // A u8 equipment count follows the 88-byte combat block.

        var projected = Assert.Single(await server.ReadProjectionAsync()).SupportProjection!;
        var items = Assert.Single(projected.Inventory.Containers).Items;
        Assert.Collection(items,
            item =>
            {
                Assert.Equal(0, item.SlotIndex);
                Assert.NotNull(item.Identity);
                Assert.Equal(4100, item.Core!.ItemId);
            },
            item =>
            {
                Assert.Equal(1, item.SlotIndex);
                Assert.Null(item.Identity);
                Assert.Equal(4201, item.Core!.ItemId);
                Assert.Equal(new byte[30], item.AvatarDetail!.JewelSocket);
            });
    }

    [Fact]
    public async Task A21_refuses_an_unencodable_page_without_replacing_a_saved_selection()
    {
        await using var server = new ServerFixture();
        var player = server.Connect("first", account: 1, character: 11);
        await server.SelectAsync(player.ConnectionId, [1, 0x35, 0x12]);
        Assert.NotEmpty(server.Reply(player.ConnectionId, expectedType: 0x019F));
        await server.ExecuteSqlAsync("""
            UPDATE character_skills SET level=1 WHERE character_id=19 AND skill_id=4660;
            INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level)
            VALUES(19,'pve',1,256,70000,1);
            """);

        await server.SelectAsync(player.ConnectionId, [1, 0x34, 0x12]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(player.ConnectionId, expectedType: 0x01E8));
        Assert.Equal(4661, await server.ReadSelectedSkillAsync());
        var domainProjection = Assert.Single(await server.ReadProjectionAsync()).SupportProjection!;
        Assert.Contains(domainProjection.SkillPage.Skills, skill => skill.SkillId == 70000);
    }

    [Fact]
    public async Task Concurrent_replacements_publish_and_persist_the_same_final_selection()
    {
        await using var server = new ServerFixture();
        var first = server.Connect("first", account: 1, character: 11);
        var other = server.Connect("other", account: 2, character: 21);
        await server.ExecuteSqlAsync("UPDATE character_skills SET level=1 WHERE character_id=19 AND skill_id=4660");

        await Task.WhenAll(
            Task.Run(() => server.SelectAsync(first.ConnectionId, [1, 0x34, 0x12])),
            Task.Run(() => server.SelectAsync(first.ConnectionId, [1, 0x35, 0x12])),
            Task.Run(() => server.SelectAsync(other.ConnectionId, [1, 44, 0])));

        var replies = server.Output.Entries.Where(entry => entry.Connection.ConnectionId == first.ConnectionId)
            .Select(entry => entry.Frames.ToArray()).ToArray();
        Assert.Equal(2, replies.Length);
        Assert.All(replies, frame => Assert.Equal(0x019F, BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1))));
        var lastSkill = BinaryPrimitives.ReadUInt16LittleEndian(replies[^1].AsSpan(GameServerFrameEncoder.HeaderLength + 20));
        Assert.Equal(lastSkill, await server.ReadSelectedSkillAsync());
        Assert.Equal(44, await server.ReadSelectedSkillAsync(owner: 21));

        await server.SelectAsync(first.ConnectionId, [1, 44, 0]);
        Assert.Equal(lastSkill, await server.ReadSelectedSkillAsync());
        Assert.Equal(44, await server.ReadSelectedSkillAsync(owner: 21));
    }

    private sealed class ServerFixture : IAsyncDisposable
    {
        private const ushort SkillInfo = 0x01E5;
        private readonly string path = Path.Combine(Path.GetTempPath(), $"dfo-striker-skill-info-{Guid.NewGuid():N}.db");
        private readonly ServiceProvider services;

        public RecordedOutbound Output { get; }
        private DungeonRunState? currentRun;

        /// <summary>The run the run and registry stand-ins show; its participant's participation is written to the activity store.</summary>
        public DungeonRunState? CurrentRun
        {
            get => currentRun;
            set
            {
                var left = currentRun?.Participant?.CharacterId;
                currentRun = value;
                if (left is { } character) TowerOccupancy.Write(character);
                if (value?.Participant?.CharacterId is { } entered && entered != left) TowerOccupancy.Write(entered);
            }
        }
        public Occupancy TowerOccupancy { get; }

        public ServerFixture(bool withSupportEquipment = false, int minimumSupportLevel = 1)
        {
            TowerOccupancy = new(this);
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Path"] = path,
                ["Networking:Enabled"] = "false",
            }).Build();
            var registration = new ServiceCollection();
            registration.AddLogging();
            registration.AddSingleton<IGameServerReadiness, NoListener>();
            new ApplicationModule().ConfigureServices(registration, configuration);
            new InfrastructureModule().ConfigureServices(registration, configuration);
            new PersistenceModule().ConfigureServices(registration, configuration);
            new NetworkingModule().ConfigureServices(registration, configuration);
            new ProtocolModule().ConfigureServices(registration, configuration);
            registration.AddSingleton<IAccountStrikerDefinitionSource>(new StrikerFixtureContent(withSupportEquipment, minimumSupportLevel));
            registration.AddSingleton<ISkillRuleDefinitionSource, StrikerSkillRules>();
            registration.AddSingleton<IDungeonRunQueryDomainService>(TestRequired.Absent<IDungeonRunQueryDomainService>(
                (_, args) => args![0] is CharacterId id && CurrentRun?.Participant?.CharacterId == id ? CurrentRun : null));
            registration.AddSingleton(TestRequired.Absent<IDungeonParticipationDomainService>((method, args) =>
            {
                if (method.Name != nameof(IDungeonParticipationDomainService.Find) || args![0] is not CharacterId id)
                    return null;
                return TowerOccupancy.GetValueOrDefault(id)
                    ?? (CurrentRun is { } run && run.Participant?.CharacterId == id
                        ? new DungeonParticipationOwner(DungeonParticipationMode.Ordinary, run.RunId.Value) : null);
            }));
            registration.AddSingleton<IGuildEconomySource>(TestRequired.Absent<IGuildEconomySource>((_, _) => new GuildContentCatalog(
                new Dictionary<uint, GuildContentDefinition> { [4] = new(4, GuildContentKind.Volunteer, 0, 1000, 1) },
                null, null, null, Volunteers: new(100, 25,
                    new Dictionary<int, GuildVolunteerPrice> { [80] = new(25_000, 0) },
                    TimeSpan.FromSeconds(20), new HashSet<int> { 200 }, new HashSet<int> { 17073 }))));
            var support = SelectCharacter.SelectCharacterPayloadTestData.CreateComplete();
            registration.AddSingleton(TestRequired.Absent<ICharacterEntryStateDomainService>((_, args) =>
                ValueTask.FromResult(support.CharacterEntry with { CharacterId = (CharacterId)args![1]! })));
            var equipment = withSupportEquipment
                ? new InventoryItemState(new ItemIdentity(1), 0, StackableItemCore.Create(8, 4100, 0),
                    new InventoryAvatarDetailState(0, 0, new byte[30], 0, 0, 0))
                : null;
            registration.AddSingleton(TestRequired.Absent<ICharacterInventoryEntryDomainService>((_, args) =>
                ValueTask.FromResult(support.CharacterInventory with
                {
                    CharacterId = (CharacterId)args![1]!,
                    Containers = equipment is null ? [] : [new(InventoryContainerType.Equipment, 0, [equipment])],
                })));
            Output = RecordedOutbound.AddTo(registration);
            services = registration.BuildServiceProvider();
            _ = services.GetRequiredService<SqliteDatabase>();
            ExecuteSqlAsync("""
                INSERT INTO accounts(account_id,m_id) VALUES(1,'first'),(2,'other');
                INSERT INTO characters(character_id,account_id,name,slot_index,job,grow_type,delete_flag,active_skill_build)
                VALUES(11,1,'owner',0,0,0,0,0), (14,1,'deleted',4,6,0,1,0),
                      (19,1,'candidate',9,3,18,0,1), (21,2,'other-owner',0,0,0,0,0),
                      (28,2,'other-candidate',7,4,17,0,0);
                INSERT INTO character_skill_builds VALUES(19,0,1),(19,1,1);
                INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level)
                VALUES(19,'pve',0,2,91,3), (19,'pve',1,4,4660,0), (19,'pve',1,5,4661,7),
                      (19,'pvp',1,4,99,9), (14,'pve',0,3,201,1), (28,'pve',0,3,44,5);
                """).GetAwaiter().GetResult();
        }

        /// <summary>
        /// The tower participations the registry stand-in shows; whatever it shows for a character, the current run's
        /// included, is written to the activity store as the registry would have written it.
        /// </summary>
        internal sealed class Occupancy(ServerFixture server)
        {
            private readonly Dictionary<CharacterId, DungeonParticipationOwner> owners = [];

            public DungeonParticipationOwner? GetValueOrDefault(CharacterId character) => owners.GetValueOrDefault(character);

            public void Add(CharacterId character, DungeonParticipationOwner owner)
            {
                owners.Add(character, owner);
                Write(character);
            }

            public void Clear()
            {
                var cleared = owners.Keys.ToArray();
                owners.Clear();
                foreach (var character in cleared) Write(character);
            }

            /// <summary>Writes what the registry stand-in now shows for <paramref name="character"/>.</summary>
            internal void Write(CharacterId character)
            {
                var shown = owners.GetValueOrDefault(character)?.Mode
                    ?? (server.CurrentRun?.Participant?.CharacterId == character ? DungeonParticipationMode.Ordinary : null);
                var held = shown switch
                {
                    DungeonParticipationMode.Ordinary => Dfo.Server.Abstractions.Activities.CharacterActivity.OrdinaryDungeon,
                    DungeonParticipationMode.IllusionTower => Dfo.Server.Abstractions.Activities.CharacterActivity.IllusionTowerDungeon,
                    DungeonParticipationMode.BossTower => Dfo.Server.Abstractions.Activities.CharacterActivity.BossTowerDungeon,
                    _ => Dfo.Server.Abstractions.Activities.CharacterActivity.None,
                };
                TestGameplay.Run(server.services, () =>
                {
                    var activities = server.services.GetRequiredService<Dfo.Server.Application.Activities.CharacterActivityStore>();
                    activities.Drop(Dfo.Server.Abstractions.Activities.CharacterActivity.Dungeon, character,
                        Dfo.Server.Application.Activities.ActivityWrite.Immediate);
                    if (held != Dfo.Server.Abstractions.Activities.CharacterActivity.None)
                        activities.Hold(held, character, null, Dfo.Server.Application.Activities.ActivityWrite.Immediate);
                });
            }
        }

        public SelectedSessionIdentity Connect(string connection, int account, int character)
        {
            var registry = services.GetRequiredService<OnlineStateRegistry>();
            var context = Output.Connections.Add(new NetworkConnectionId(connection));
            TestGameplay.Run(services, () => registry.RegisterConnection(context));
            return services.GetRequiredService<ISelectedSessionDomainService>().InWorld(
                registry, new(account), new(character), connection);
        }

        public void Disconnect(SelectedSessionIdentity session) =>
            TestGameplay.Run(services, () => services.GetRequiredService<ISelectedSessionDomainService>().ReleaseExact(session));

        public Task QueryAsync(NetworkConnectionId connection, byte[] body, bool fresh = true) =>
            DispatchAsync(connection, body, SkillInfo, fresh);

        private Task DispatchAsync(NetworkConnectionId connection, byte[] body, ushort type, bool fresh)
        {
            var metadata = new GameMessageMetadata(1, type, 0, 1)
            {
                InboundOrdinal = 1, SequenceIsFresh = fresh,
            };
            var decoder = services.GetRequiredService<GameMessageDecoderRegistry>().Find(1, type);
            Assert.NotNull(decoder);
            var request = decoder.Decode(metadata.WithRawBody(body), body);
            Assert.NotNull(request);
            return services.GetRequiredService<INetworkMessageDispatcher>()
                .DispatchAsync(new NetworkDispatchContext(Output.Connections.Add(connection)), request, default).AsTask();
        }

        public byte[] Reply(NetworkConnectionId connection, bool clear = true, ushort expectedType = SkillInfo)
        {
            var frame = Assert.Single(Output.Entries, entry => entry.Connection.ConnectionId == connection).Frames.ToArray();
            if (clear)
                Output.Clear();
            Assert.Equal(expectedType == 0x019F ? (byte)0 : (byte)1, frame[0]);
            Assert.Equal(expectedType, BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)));
            return frame[GameServerFrameEncoder.HeaderLength..];
        }

        public async Task ExecuteSqlAsync(string sql)
        {
            await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Pooling = false,
            }.ToString());
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync();
        }

        public Task SeedGuildAsync() => ExecuteSqlAsync("""
            INSERT INTO accounts(account_id,m_id) VALUES(3,'outsider');
            INSERT INTO characters(character_id,account_id,name,slot_index,level,job,grow_type)
            VALUES(31,3,'stranger',0,80,4,17);
            UPDATE characters SET level=80 WHERE character_id IN (11,28);
            INSERT INTO character_stats(character_id,carried_gold) VALUES(11,50000),(28,100);
            INSERT INTO guilds(guild_id,name,name_key,promotion,gm_points,created_at)
            VALUES(1,'fixture','fixture','',10000,0);
            INSERT INTO guild_members(guild_id,character_id,is_leader,joined_at)
            VALUES(1,11,1,0),(1,28,0,0);
            """);

        public async Task<byte[]> GuildCommandAsync(SelectedSessionIdentity session, ushort type, byte[] body)
        {
            await DispatchAsync(session.ConnectionId, body, type, fresh: true);
            var reply = Assert.Single(Output.Entries.Where(entry => entry.Connection.ConnectionId == session.ConnectionId)
                .SelectMany(entry => Frames(entry.Frames.ToArray())),
                frame => frame[0] == 1 && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == type);
            Output.Clear();
            return reply[GameServerFrameEncoder.HeaderLength..];
        }

        private static IEnumerable<byte[]> Frames(byte[] batch)
        {
            for (var offset = 0; offset < batch.Length;)
            {
                var length = BinaryPrimitives.ReadInt32LittleEndian(batch.AsSpan(offset + 3));
                yield return batch[offset..(offset + length)];
                offset += length;
            }
        }

        public ValueTask<GuildVolunteerPanel> GuildVolunteersAsync(SelectedSessionIdentity session) =>
            services.GetRequiredService<IGuildVolunteerDomainService>().ReadAsync(session.CharacterId, default);

        public DungeonRunState PutRun(CharacterId character, int dungeonId, int mapId)
        {
            var cell = new MazeCell(0, 0);
            var layout = new DungeonLayout(dungeonId, 0, 1, 1, cell, cell, mapId, 42,
                new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(mapId) });
            CurrentRun = new(layout, cell, mapId, new HashSet<MazeCell> { cell }, DateTimeOffset.UtcNow,
                RunId: DungeonRunId.New(), Participant: new(new(1), character, 0, true),
                ReadyParticipants: new HashSet<CharacterId> { character }, CurrentCellState: DungeonCellSeed.CompleteEmpty(cell, mapId).Snapshot());
            return CurrentRun;
        }

        public async Task<long> ReadNumberAsync(string sql)
        {
            await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
                { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            return (long)(await command.ExecuteScalarAsync() ?? throw new InvalidOperationException("Expected a numeric row."));
        }

        public async ValueTask DisposeAsync()
        {
            await services.DisposeAsync();
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
            SqliteConnection.ClearPool(connection);
            using var readOnly = new SqliteConnection(new SqliteConnectionStringBuilder(connection.ConnectionString)
            {
                Mode = SqliteOpenMode.ReadOnly,
            }.ToString());
            SqliteConnection.ClearPool(readOnly);
            File.Delete(path);
        }

        public Task SelectAsync(NetworkConnectionId connection, byte[] body) =>
            DispatchAsync(connection, body, type: 0x01E8, fresh: true);

        public async Task<int?> ReadSelectedSkillAsync(int owner = 11)
        {
            await using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT skill_id FROM character_mercenary_support WHERE owner_character_id=@owner";
            command.Parameters.AddWithValue("@owner", owner);
            return await command.ExecuteScalarAsync() is long skill ? checked((int)skill) : null;
        }

        public async Task<IReadOnlyList<AccountCharacterRelationEntryState>> ReadProjectionAsync()
        {
            var account = new AccountId(1);
            var roster = await services.GetRequiredService<ICharacterRosterDomainService>().GetAccountRosterAsync(account, default);
            var skill = await ReadSelectedSkillAsync() ?? throw new InvalidOperationException("Selection missing");
            var seed = SelectCharacter.SelectCharacterPayloadTestData.CreateComplete().Account;
            var saved = seed with
            {
                AccountId = account,
                Relations = seed.Relations with
                {
                    CharacterRelations = [new(new(11), 0, new(19), skill, 0)],
                },
            };
            var result = await services.GetRequiredService<IAccountStrikerSelectionDomainService>()
                .CompleteEntryAsync(roster, new(11), saved, DateTimeOffset.UnixEpoch, default);
            return result.Relations.CharacterRelations;
        }

        private sealed class StrikerFixtureContent(bool withSupportEquipment, int minimumSupportLevel) : IAccountStrikerDefinitionSource
        {
            public AccountStrikerDefinition Load() => new(minimumSupportLevel, 1,
                new Dictionary<(int, int, int), int>
                {
                    [(3, 2, 4660)] = 1, [(3, 2, 4661)] = 2, [(3, 2, 91)] = 3, [(4, 1, 44)] = 4,
                    [(4, 1, 45)] = 5, [(4, 1, 46)] = 6,
                },
                new Dictionary<(int, int), IReadOnlyList<int>>
                {
                    [(3, 2)] = withSupportEquipment ? [4200, 4201] : [],
                });
        }

        private sealed class StrikerSkillRules : ISkillRuleDefinitionSource
        {
            public SkillRuleCatalog Get(byte job)
            {
                var levels = new Dictionary<int, int> { [44] = 30, [45] = 40, [46] = 85 };
                return new(levels.ToDictionary(entry => entry.Key, entry => new SkillRuleDefinition(
                    entry.Key, "", "", false, [], [], [], [], entry.Value, 1, [], false, 0, 0, 0, true, 0, 0)),
                    [], [], new HashSet<CharacterCareer>());
            }
        }

        private sealed class NoListener : IGameServerReadiness
        {
            public bool NetworkEnabled => false;
            public bool IsReady => false;
        }
    }
}
