using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed class HerasTrialProtocolTests
{
    [SkippableTheory]
    [InlineData(100, 64932)]
    [InlineData(0, 64923)]
    public async Task Both_routes_play_through_the_registered_A21_messages(int midBossPercent, int bossCode)
    {
        var archive = Environment.GetEnvironmentVariable("HERAS_TRIAL_PVF_PATH");
        Skip.IfNot(File.Exists(archive), "Generate the trial PVF and set HERAS_TRIAL_PVF_PATH.");
        using var fixture = new ShopFixture(useArchive: true, configure: services =>
        {
            services.AddSingleton(new PvfContentOptions { ArchivePath = archive! });
            services.Remove(services.Last(descriptor => descriptor.ServiceType == typeof(ICharacterSkillPointDomainService)));
            services.Remove(services.Last(descriptor => descriptor.ServiceType == typeof(IDungeonExperienceProgressionPolicySource)));
            services.Remove(services.Last(descriptor => descriptor.ServiceType == typeof(IItemPlacementDefinitionSource)));
            services.AddSingleton<QuestTestCommands.PublishedView>();
            services.AddSingleton<ISelectedCharacterCurrentViewDomainService, TrialCharacterView>();
            services.AddSingleton(p => new HerasTrialRuleService(true, midBossPercent,
                p.GetRequiredService<IDungeonRoomActorSource>(), p.GetRequiredService<IDungeonRoomObjectSource>()));
        });
        fixture.SetLevel(70, 1);
        fixture.Sql("""
            INSERT INTO character_condition(character_id,pc_room_state) VALUES(1,0);
            INSERT INTO character_settings(character_id) VALUES(1);
            INSERT INTO character_pvp_record(character_id) VALUES(1);
            INSERT INTO character_pvp_skill_state(character_id) VALUES(1);
            INSERT INTO character_expert_job(character_id) VALUES(1);
            """);
        fixture.Services.GetRequiredService<IIndependentDropRuleService>().Initialize();
        fixture.Services.GetRequiredService<IExtraDropRuleService>().Initialize();
        fixture.Services.GetRequiredService<IMonsterDeclaredDropRuleService>().Initialize();
        fixture.Services.GetRequiredService<IWorldDropRuleService>().Initialize();
        var runs = fixture.Services.DungeonRuns();
        DungeonRunState Run() => Assert.IsType<DungeonRunState>(runs.Find(fixture.Session.CharacterId));
        byte[][] Frames(ushort opcode, byte command) => fixture.Sender.Outbound.Frames
            .Where(frame => frame[0] == command && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == opcode).ToArray();
        ValueTask Send(ushort opcode, byte[] body) => EffectRequestTransport.SendRaw(fixture,
            new(1, opcode, 0, EffectRequestTransport.FreshSequence(fixture)), body);
        ValueTask Ready() => Send(0x25, new byte[8]);
        ValueTask Move(MazeCell cell) => Send(0x2D, [cell.X, cell.Y, 0, 0, 0, 0, 0, 0, 0, 0]);
        async ValueTask Kill(params ushort[] ids)
        {
            foreach (var id in ids)
            {
                var body = new byte[62];
                BinaryPrimitives.WriteUInt32LittleEndian(body, id);
                BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(4), fixture.Session.WireUserId);
                await Send(0x27, body);
            }
        }
        ValueTask ClearRoom() => Kill([.. Run().CurrentCellState.Actors
            .Where(actor => actor.BlocksClear && !actor.IsDead).Select(actor => actor.Sequence)]);

        ValueTask Enter()
        {
            TestGameplay.Run(fixture.Services, () => fixture.Services.GetRequiredService<IDungeonEntryIntentDomainService>()
                .Record(fixture.Session, DungeonEntryIntent.Directed(3900)));
            var selection = new byte[15];
            BinaryPrimitives.WriteInt32LittleEndian(selection, 3900);
            selection[4] = 1;
            return Send(0x10, selection);
        }
        await Enter();
        var run = Run();
        var firstRunId = run.RunId;
        var mode = Assert.IsType<DungeonRunMode.HerasTrial>(run.Layout.Mode);
        Assert.Equal(25, run.Layout.Cells.Count);
        Assert.Equal(1, Assert.Single(Frames(0x1C, 0))[20]); // client selects local maze index 1
        Assert.Equal(2, (await fixture.Services.GetRequiredService<IHerasQuotaDomainService>()
            .ReadQuotaAsync(fixture.Session.CharacterId, default)).Remaining);
        await Ready();
        Assert.Contains(fixture.Session.CharacterId, Run().ReadyParticipants);
        ushort? firstTrapSequence = null;

        for (var step = 0; !Run().IsBossRoom && step < 26; step++)
        {
            run = Run();
            if (mode.Plan.Gates.TryGetValue(run.CurrentCell, out var gate))
            {
                await Send(0x408, [0]);
                Assert.Equal(0, Frames(0x408, 1)[^1][15]);
                firstTrapSequence ??= EffectRequestTransport.FreshSequence(fixture);
                await Send(0x408, []);
                byte[] expected = [1, gate.Target.X, gate.Target.Y, midBossPercent == 100 ? (byte)0 : (byte)1];
                Assert.Equal(expected, Frames(0x408, 1)[^1][15..]);
                await Send(0x408, []);
                Assert.Equal(expected, Frames(0x408, 1)[^1][15..]);
                await Move(gate.Exit);
                Assert.Equal(run.RoomVersion, Run().RoomVersion); // guards still alive
                await ClearRoom();
                await Move(new(250, 250));
                Assert.Equal(run.RoomVersion, Run().RoomVersion);
                await Move(gate.Exit);
                Assert.Equal(gate.Target, Run().CurrentCell);
                var state = Assert.IsType<DungeonRunModeState.HerasTrial>(Run().ModeState);
                Assert.Null(state.Pending);
                Assert.Contains(run.CurrentCell, state.UsedGates);
                Assert.Equal(gate.ExperienceBonusPercent, state.ExperienceBonusAt(fixture.Clock.GetUtcNow()));
                Assert.NotEmpty(Frames(0x1F7, 0));
                await Send(0x408, []);
                Assert.Equal(0, Frames(0x408, 1)[^1][15]);
            }
            else
            {
                await ClearRoom();
                // Follow alternating columns in the generated maze.
                var cell = run.CurrentCell;
                var target = cell.X % 2 == 0
                    ? cell.Y == 4 ? new MazeCell((byte)(cell.X + 1), 4) : new MazeCell(cell.X, (byte)(cell.Y + 1))
                    : cell.Y == 0 ? new MazeCell((byte)(cell.X + 1), 0) : new MazeCell(cell.X, (byte)(cell.Y - 1));
                Assert.True(Run().IsCleared, $"Room {run.CurrentRoomMapId} has surviving actors: "
                    + string.Join(", ", Run().CurrentCellState.Actors.Where(actor => actor.BlocksClear && !actor.IsDead)
                        .Select(actor => actor.Actor.Code)));
                Assert.Equal(target, mode.Plan.ResolveMove(Run(), target));
                await Move(target);
                Assert.Equal(target, Run().CurrentCell);
            }
            Assert.Equal(run.RoomVersion + 1, Run().RoomVersion);
            await Ready();
        }

        Assert.True(Run().IsBossRoom);
        var boss = Assert.Single(Run().CurrentCellState.Actors, actor => actor.Actor.Code == bossCode);
        if (midBossPercent == 100)
        {
            var comparableGuards = Run().CurrentCellState.Actors
                .Where(actor => actor.Actor.Code == 64909).GroupBy(actor => actor.Actor.ActorType)
                .First(group => group.Count() >= 2).Take(2).ToArray();
            int Experience() => fixture.Scalar("SELECT exp FROM characters WHERE character_id=1");
            var before = Experience();
            await Kill(comparableGuards[0].Sequence);
            var buffed = Experience() - before;
            fixture.Clock.Advance(TimeSpan.FromSeconds(60));
            var afterBuff = Experience();
            await Kill(comparableGuards[1].Sequence);
            var normal = Experience() - afterBuff;
            Assert.True(buffed > normal && normal > 0, $"Expected a timed XP difference, got {buffed} vs {normal}.");
            Assert.False(Run().ClearOpen);
        }
        await ClearRoom();
        Assert.True(Run().ClearOpen);
        Assert.Single(Frames(0x1F, 0));
        var parts = Run().CurrentCellState.GroundItems.Where(item => item.ItemId == 490002846).ToArray();
        Assert.NotEmpty(parts);
        await Kill(boss.Sequence);
        Assert.Equal(parts.Select(item => item.Number), Run().CurrentCellState.GroundItems
            .Where(item => item.ItemId == 490002846).Select(item => item.Number));
        Assert.Single(Frames(0x1F, 0));
        var part = parts[0];
        var previousParts = fixture.Count(490002846);
        var pickup = new byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(pickup, part.Number);
        await Send(0x2B, pickup);
        await Send(0x2B, pickup);
        Assert.Equal(previousParts + part.Count, fixture.Count(490002846));
        await Send(0x2E, new byte[11]);
        Assert.True(Run().IsSettled);
        var settledExperience = fixture.Scalar("SELECT exp FROM characters WHERE character_id=1");
        await Send(0x2E, new byte[11]);
        Assert.Equal(settledExperience, fixture.Scalar("SELECT exp FROM characters WHERE character_id=1"));
        await Send(0x2A, []);
        Assert.Null(runs.Find(fixture.Session.CharacterId));
        Assert.Equal(2, (await fixture.Services.GetRequiredService<IHerasQuotaDomainService>()
            .ReadQuotaAsync(fixture.Session.CharacterId, default)).Remaining);

        await Enter();
        Assert.NotEqual(firstRunId, Run().RunId);
        Assert.Null(Run().ModeState);
        await Ready();
        for (byte y = 1; y <= 2; y++)
        {
            await ClearRoom();
            await Move(new(0, y));
            await Ready();
        }
        await ClearRoom();
        await Move(new(0, 3));
        Assert.Equal(new MazeCell(0, 2), Run().CurrentCell);
        var replies = Frames(0x408, 1).Length;
        await EffectRequestTransport.SendRaw(fixture, new(1, 0x408, 0, firstTrapSequence!.Value), []);
        Assert.Equal(replies, Frames(0x408, 1).Length);
        Assert.Null(Run().ModeState);
        await Send(0x408, []);
        Assert.NotNull(Assert.IsType<DungeonRunModeState.HerasTrial>(Run().ModeState).Pending);
        var abandonedRunId = Run().RunId;
        await Send(0x2A, []);
        Assert.Null(runs.Find(abandonedRunId));
        await Send(0x408, []);
        Assert.Equal(0, Frames(0x408, 1)[^1][15]);
        Assert.Equal(1, (await fixture.Services.GetRequiredService<IHerasQuotaDomainService>()
            .ReadQuotaAsync(fixture.Session.CharacterId, default)).Remaining);
    }

    private sealed class TrialCharacterView(QuestTestCommands.PublishedView baseline) : ISelectedCharacterCurrentViewDomainService
    {
        public async ValueTask<SelectCharacterResult?> TryLoadAsync(SelectedSessionIdentity session, CancellationToken ct)
        {
            var result = await baseline.TryLoadAsync(session, ct);
            if (result is null) return null;
            var position = result.Character.Position;
            return result with { World = result.World with { Channel = result.World.Channel with
            {
                Spawn = new(position.TownId, position.AreaId, position.X, position.Y, position.Direction, 3, false, true),
            } } };
        }
    }
}
