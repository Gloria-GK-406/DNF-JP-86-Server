using Dfo.Server.Application.Events;
using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Notifications;
using Microsoft.Extensions.Logging;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.Mailbox;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Tests.World;

public sealed class CaptureAntonieProtocolFlowTests
{
    private const int Dungeon = 17;
    private const int Egg = 10004568;

    [PvfTheory]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    public async Task Ordinary_dungeon_capture_uses_committed_kills_and_mails_the_reward_once(bool hunt, bool finish, bool expire)
    {
        var logs = new RecordingLoggerProvider();
        using var fixture = CreateFixture(logs, Dungeon, expire);
        await EnterAsync(fixture, logs, Dungeon, 55, 1, enabled: true);
        var run = CurrentRun(fixture);
        var plan = Assert.IsType<CaptureObjectMissionPlan>(run.Layout.CaptureMission);
        Assert.InRange(plan.MonsterCode, 120120, 120123);
        Assert.Equal(Egg, plan.RewardItemId);
        Assert.Equal(plan.MonsterCode - 120120, plan.RewardRow);
        Assert.Equal(plan.RewardRow < 2 ? 1 : 2, plan.RewardCount);

        await Wire(fixture, 0x25, new byte[8]);
        await Wire(fixture, 0x25, new byte[8]);
        var start = Assert.Single(Notifications(fixture, 0x266));
        Assert.Equal(5, start.Length);
        Assert.Equal(1, start[0]);
        Assert.Equal(plan.MonsterCode, BinaryPrimitives.ReadInt32LittleEndian(start.AsSpan(1)));
        Assert.Empty(Notifications(fixture, 0x267));
        await Wire(fixture, 0x2E, new byte[53]);
        Assert.Equal(0, ActivityMailCount(fixture));

        run = await Climb(fixture, run);
        Assert.Equal(plan.Cell, run.CurrentCell);
        Assert.Equal(DungeonRoomKind.Ordinary, run.CurrentRoomKind);
        var target = Assert.Single(run.CurrentCellState.Actors, actor => actor.IsCaptureMissionTarget);
        Assert.False(target.BlocksClear);
        var room = Notifications(fixture, 0x1D).Last();
        Assert.Contains(Enumerable.Range(0, room[18]), index =>
        {
            var row = room.AsSpan(19 + index * 21);
            return BinaryPrimitives.ReadUInt16LittleEndian(row[6..]) == target.Sequence
                && BinaryPrimitives.ReadInt32LittleEndian(row[8..]) == plan.MonsterCode;
        });

        if (hunt)
        {
            await Kill(fixture, target.Sequence);
            await Kill(fixture, target.Sequence);
            Assert.Equal(new byte[] { 1, 2, 0, 0 }, Assert.Single(Notifications(fixture, 0x267)));
        }
        if (!finish)
        {
            await Wire(fixture, 0x84, []);
            await Wire(fixture, 0x2E, new byte[53]);
            Assert.Single(Notifications(fixture, 0x267));
            Assert.Equal(0, ActivityMailCount(fixture));
            return;
        }

        if (expire) fixture.Clock.Advance(TimeSpan.FromSeconds(11));
        while (!run.IsBossRoom)
            run = await Climb(fixture, CurrentRun(fixture));
        foreach (var actor in run.CurrentCellState.Actors.Where(actor => actor.Actor.IsBoss))
            await Kill(fixture, actor.Sequence);

        Assert.True(CurrentRun(fixture).ClearOpen);
        await Wire(fixture, 0x2E, new byte[53]);
        await Wire(fixture, 0x2E, new byte[53]);

        var success = hunt && !expire;
        var results = Notifications(fixture, 0x267);
        Assert.Equal(hunt ? 2 : 1, results.Count);
        Assert.Equal(new byte[] { 1, hunt ? (byte)2 : (byte)1, success ? (byte)2 : (byte)1,
            success ? plan.RewardRow : (byte)0 }, results.Last());
        Assert.Equal(success ? 1 : 0, ActivityMailCount(fixture));

        if (success)
        {
            await Wire(fixture, 0x84, []);
            fixture.Sender.Messages.Clear();
            await Wire(fixture, 0x60, []);
            var inbox = Assert.Single(fixture.Sender.Messages.OfType<MailboxStateMessage>());
            var attachment = Assert.Single(inbox.Mailbox.Messages.SelectMany(mail => mail.Attachments), item => item.ItemTemplateId == Egg);
            Assert.Equal(plan.RewardCount, attachment.ItemCount);
            var claim = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(claim, MailboxIds.Attachment(attachment.AttachmentId));
            await Wire(fixture, 0x5F, claim);
            await Wire(fixture, 0x5F, claim);
            Assert.Equal(new byte[] { 0, 21 }, fixture.Sender.Messages.OfType<MailboxClaimResponse>().Select(response => response.Error));
            Assert.Equal(plan.RewardCount, fixture.Count(Egg));
            Assert.Equal(1, ActivityMailCount(fixture));
        }
    }

    [PvfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Level_86_can_enter_Grandine_and_only_an_open_activity_starts_capture(bool enabled)
    {
        var logs = new RecordingLoggerProvider();
        using var fixture = CreateFixture(logs, 104, expire: false);
        await EnterAsync(fixture, logs, 104, 86, 0, enabled);
        Assert.Equal(enabled, CurrentRun(fixture).Layout.CaptureMission is not null);
        await Wire(fixture, 0x25, new byte[8]);
        Assert.Equal(enabled ? 1 : 0, Notifications(fixture, 0x266).Count);
    }

    private static ShopFixture CreateFixture(RecordingLoggerProvider logs, int dungeon, bool expire)
    {
        var fixture = new ShopFixture(services =>
        {
            services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(logs));
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["CaptureAntonie:ChancePercent"] = "100",
                ["CaptureAntonie:DungeonIds:0"] = dungeon.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["CaptureAntonie:LimitSeconds"] = expire ? "10" : "0",
            }).Build();
            services.AddSingleton(CaptureAntonieOptions.Read(configuration));
            services.AddSingleton<ISelectedCharacterCurrentViewDomainService, EntryFailureProbe.CompleteView>();
            services.AddSingleton<IDungeonExperienceProgressionPolicySource, PvfDungeonExperienceProgressionPolicySource>();
            services.RemoveAll<IItemPlacementDefinitionSource>();
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>();
            services.RemoveAll<ICharacterSkillPointDomainService>();
            services.AddSingleton<ICharacterSkillPointDomainService, CharacterSkillPointDomainService>();
        }, useArchive: true);

        fixture.Services.GetRequiredService<IIndependentDropRuleService>().Initialize();
        fixture.Services.GetRequiredService<IExtraDropRuleService>().Initialize();
        fixture.Services.GetRequiredService<IMonsterDeclaredDropRuleService>().Initialize();
        fixture.Services.GetRequiredService<IWorldDropRuleService>().Initialize();
        return fixture;
    }

    private static async Task EnterAsync(ShopFixture fixture, RecordingLoggerProvider logs, int dungeon,
        byte level, byte difficulty, bool enabled)
    {
        fixture.SetLevel(level);
        fixture.Sql($$"""
            INSERT INTO character_condition(character_id,pc_room_state) VALUES(1,0);
            INSERT INTO character_pvp_record(character_id) VALUES(1);
            INSERT INTO character_pvp_skill_state(character_id) VALUES(1);
            INSERT INTO character_settings(character_id) VALUES(1);
            INSERT INTO character_expert_job(character_id) VALUES(1);
            INSERT INTO event_configuration(event_id,revision,input) VALUES({{CaptureAntonieEvent.EventId}},1,
              '{"SeasonId":"permanent","Enabled":{{(enabled ? "true" : "false")}},"Title":"Antonie","ShortName":"Antonie","Description":"","StartNotice":"","EndNotice":"","StartsAt":"2026-09-01T00:00:00Z","EndsAt":"2026-10-01T00:00:00Z"}');
            """);
        if (dungeon == 104)
            fixture.Sql("INSERT INTO character_invisible_flags(character_id,slot_index,flag_value) VALUES(1,2590,1),(1,2602,1);");
        TestGameplay.Run(fixture.Services, () =>
        {
            var gate = new CharacterPositionState(2, 0, 0, 0, 0);
            fixture.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().Begin(fixture.Session, gate, 100);
            fixture.Services.GetRequiredService<IDungeonEntryIntentDomainService>().Record(fixture.Session, DungeonEntryIntent.Interactive);
        });
        var enter = new byte[15];
        BinaryPrimitives.WriteInt32LittleEndian(enter, dungeon);
        enter[4] = difficulty;
        await Wire(fixture, 0x10, enter);
        Assert.True(Notifications(fixture, 0x1D).Count > 0, string.Join(Environment.NewLine, logs.Entries.Select(entry => entry.Message + entry.Error)));
    }

    private static async Task<DungeonRunState> Climb(ShopFixture fixture, DungeonRunState run)
    {
        foreach (var actor in run.CurrentCellState.Actors.Where(actor => actor.BlocksClear && !actor.IsDead))
            await Kill(fixture, actor.Sequence);
        // The selected PVF maze is the single-column ascent to the boss.
        var next = run.CurrentCell with { Y = checked((byte)(run.CurrentCell.Y - 1)) };
        await Wire(fixture, 0x2D, [next.X, next.Y, 0, 0, 0, 0, 0, 0, 0, 0]);
        await Wire(fixture, 0x25, new byte[8]);
        var moved = CurrentRun(fixture);
        Assert.Equal(next, moved.CurrentCell);
        return moved;
    }

    private static DungeonRunState CurrentRun(ShopFixture fixture) => TestGameplay.Run(fixture.Services,
        () => Assert.IsType<DungeonRunState>(fixture.Services.GetRequiredService<IDungeonRunQueryDomainService>()
            .Find(fixture.Session.CharacterId)));

    private static int ActivityMailCount(ShopFixture fixture) =>
        fixture.Scalar("SELECT COUNT(*) FROM mailbox_messages WHERE delivery_key LIKE 'capture-antonie:%'");

    private static IReadOnlyList<byte[]> Notifications(ShopFixture fixture, ushort type) =>
        fixture.Sender.Outbound.Frames.Where(frame => frame[0] == 0
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == type).Select(frame => frame[15..]).ToArray();

    private static ValueTask Kill(ShopFixture fixture, ushort sequence)
    {
        var body = new byte[62];
        BinaryPrimitives.WriteUInt32LittleEndian(body, sequence);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(4), fixture.Session.WireUserId);
        return Wire(fixture, 0x27, body);
    }

    private static ValueTask Wire(ShopFixture fixture, ushort type, byte[] body) =>
        EffectRequestTransport.SendRaw(fixture, new GameMessageMetadata(1, type, 0, EffectRequestTransport.FreshSequence(fixture)), body);
}
