using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Mail;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.ReturnToSelection;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class PcRoomTimePointFlowTests
{
    private const string Activity = "pcroom-time-point";

    [Fact]
    public async Task Enabled_attendance_and_pc_room_states_follow_the_same_calendar_in_order()
    {
        await using var server = await StartAsync(eligible: true);
        await server.SeedPlayerAsync();
        await EnableAsync(server);
        foreach (var attendance in new[] { ManagedEvents.Attendance, "daily-attendance" })
        {
            await server.SetAsync(attendance, EventOperation.Configure, ManagedEventBaselineHost.Edit(attendance));
            await server.SetAsync(attendance, EventOperation.Enable);
        }

        await server.SelectCharacterAsync();

        Assert.True(server.HasPcRoomCalendar());
        var opcodes = server.SelectedFrames.Where(frame => frame[0] == 0)
            .Select(frame => BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)))
            .Where(type => type is 0x006C or 0x042D or 0x049D or 0x0232);
        Assert.Equal<ushort>([0x006C, 0x042D, 0x049D, 0x0232], opcodes);
    }

    [Fact]
    public async Task Active_activity_keeps_restricted_players_out_of_the_calendar_and_rewards()
    {
        await using var server = await StartAsync(eligible: false);
        await server.SeedPlayerAsync();
        await EnableAsync(server);
        await server.SelectCharacterAsync();
        Assert.False(server.HasPcRoomCalendar());
        Assert.Null(server.LatestPcRoomState());

        server.Now = server.Now.AddMinutes(3);
        await server.RunPcRoomTickAsync();
        await server.DispatchPcRoomAsync(0, 0xFF);
        await server.DispatchPcRoomAsync(1, 0xFF);
        Assert.Null(server.LatestPcRoomState());
        Assert.Empty(await server.PcRoomMailItemsAsync());
    }

    [Fact]
    public async Task Online_ticks_and_claim_requests_resume_after_relogin_and_rewards_settle_once_per_stage()
    {
        await using var server = await StartAsync(eligible: true);
        await server.SeedPlayerAsync();
        server.Now = new DateTimeOffset(2035, 6, 12, 5, 57, 0, TimeSpan.FromHours(8));
        await EnableAsync(server);
        await server.SelectCharacterAsync();
        Assert.True(server.HasPcRoomCalendar());
        Assert.Equal(new PcRoomTimePointState(0, 0, 0, 0), server.LatestPcRoomState());

        server.Now = server.Now.AddSeconds(40);
        await server.DispatchPcRoomAsync(1, 0xFF);
        Assert.Equal(new PcRoomTimePointState(40, 0, 0, 0), server.LatestPcRoomState());
        Assert.Empty(await server.PcRoomMailItemsAsync());

        server.Now = server.Now.AddSeconds(20);
        await server.RunPcRoomTickAsync();
        Assert.Equal(new PcRoomTimePointState(60, 0, 0, 0), server.LatestPcRoomState());
        await server.DispatchPcRoomAsync(1, 0xFF);
        await server.DispatchPcRoomAsync(1, 0xFF);
        Assert.Equal(new PcRoomTimePointState(60, 0, 1, 0), server.LatestPcRoomState());
        Assert.Equal(1, Assert.Single(await server.PcRoomMailItemsAsync()).Count);

        server.Now = server.Now.AddSeconds(15);
        await server.ReturnForPcRoomAsync();
        Assert.False(server.PlayerIsInWorld);
        server.Now = server.Now.AddSeconds(45);
        await server.SelectCharacterAsync();
        Assert.Equal(new PcRoomTimePointState(75, 0, 1, 0), server.LatestPcRoomState());

        server.Now = server.Now.AddSeconds(45);
        await server.DispatchPcRoomAsync(0, 0xFF);
        Assert.Equal(new PcRoomTimePointState(120, 1, 1, 0), server.LatestPcRoomState());
        await server.DispatchPcRoomAsync(0x10, 1);
        await server.DispatchPcRoomAsync(0x10, 4);
        Assert.Single(await server.PcRoomMailItemsAsync());
        await server.DispatchPcRoomAsync(0x10, 0);
        await server.DispatchPcRoomAsync(0x10, 0);
        Assert.Equal(new PcRoomTimePointState(120, 1, 1, 1), server.LatestPcRoomState());
        Assert.Equal([1, 3], (await server.PcRoomMailItemsAsync()).Select(item => item.Count).Order());

        server.Now = server.Now.AddSeconds(45);
        await server.RunPcRoomTickAsync();
        Assert.Equal(new PcRoomTimePointState(30, 1, 0, 1), server.LatestPcRoomState());
        await server.DispatchPcRoomAsync(1, 0xFF);
        Assert.Equal(2, (await server.PcRoomMailItemsAsync()).Length);

        server.Now = server.Now.AddSeconds(30);
        await server.DispatchPcRoomAsync(1, 0xFF);
        Assert.Equal(new PcRoomTimePointState(60, 1, 1, 1), server.LatestPcRoomState());
        Assert.Equal([1, 1, 3], (await server.PcRoomMailItemsAsync()).Select(item => item.Count).Order());
    }

    [Fact]
    public async Task Failed_mail_write_leaves_the_stage_available_to_retry()
    {
        await using var server = await StartAsync(eligible: true);
        await server.SeedPlayerAsync();
        await EnableAsync(server);
        await server.SelectCharacterAsync();
        server.Now = server.Now.AddMinutes(1);
        await server.RunPcRoomTickAsync();

        await server.BlockPcRoomMailAsync(true);
        var error = await Assert.ThrowsAnyAsync<Exception>(() => server.DispatchPcRoomAsync(1, 0xFF));
        Assert.IsType<SqliteException>(error.GetBaseException());
        Assert.Empty(await server.PcRoomMailItemsAsync());

        await server.BlockPcRoomMailAsync(false);
        await server.DispatchPcRoomAsync(0, 0xFF);
        Assert.Equal(new PcRoomTimePointState(60, 0, 0, 0), server.LatestPcRoomState());
        await server.DispatchPcRoomAsync(1, 0xFF);
        Assert.Equal(new PcRoomTimePointState(60, 0, 1, 0), server.LatestPcRoomState());
        Assert.Single(await server.PcRoomMailItemsAsync());
    }

    private static Task<ManagedEventBaselineHost> StartAsync(bool eligible) =>
        ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton<IPcRoomTimePointDefinitionSource, Content>();
            services.AddSingleton<IDailyAttendanceDefinitionSource, DailyAttendanceTests.FixtureRewards>();
            services.AddSingleton<IItemUseRuleDefinitionSource, NoItemUseRules>();
            services.AddSingleton<ITownDefinitionSource, NoTownContent>();
            if (eligible) services.AddSingleton<IPcRoomTimePointEligibility, TestEligibility>();
        });

    private static async Task EnableAsync(ManagedEventBaselineHost server)
    {
        var edit = ManagedEventBaselineHost.Edit(Activity) with { Start = server.Now.AddHours(-1), End = server.Now.AddDays(1) };
        await server.SetAsync(Activity, EventOperation.Configure, edit);
        await server.SetAsync(Activity, EventOperation.Enable);
    }

    private sealed class Content : IPcRoomTimePointDefinitionSource
    {
        public PcRoomTimePointDefinition Read() => new([new(60_000, 3, 1), new(120_000, 3, 2)], [new(1, 3, 3)]);
    }

    private sealed class TestEligibility : IPcRoomTimePointEligibility
    {
        public bool IsEligible(AccountId account) => account.Value == 1;
    }

    private sealed class NoItemUseRules : IItemUseRuleDefinitionSource
    {
        public ValueTask<ItemUseRule?> GetAsync(int itemId, CancellationToken ct) => ValueTask.FromResult<ItemUseRule?>(null);
    }

    private sealed class NoTownContent : ITownDefinitionSource
    {
        public ValueTask<IReadOnlyList<TownDefinition>> GetAllAsync(CancellationToken ct) =>
            ValueTask.FromResult<IReadOnlyList<TownDefinition>>([]);

        public ValueTask<TownDefinition?> GetAsync(int townId, CancellationToken ct) =>
            ValueTask.FromResult<TownDefinition?>(null);

        public ValueTask<MapGeometry?> GetMapGeometryAsync(string mapPath, CancellationToken ct) =>
            ValueTask.FromResult<MapGeometry?>(null);
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    internal bool HasPcRoomCalendar() => SelectedMessages.OfType<EventInformationMessage>()
        .Any(message => message.Information.Any(info => info.EventId == 228));

    internal PcRoomTimePointState? LatestPcRoomState()
    {
        var frame = SelectedFrames.LastOrDefault(frame => frame[0] == 0 && Opcode(frame) == 0x0232);
        if (frame is null) return null;
        Assert.Equal(32, frame.Length);
        var body = frame.AsSpan(15);
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(body[9..]));
        return new(BinaryPrimitives.ReadUInt32LittleEndian(body), BinaryPrimitives.ReadUInt32LittleEndian(body[4..]),
            body[8], BinaryPrimitives.ReadUInt32LittleEndian(body[13..]));
    }

    internal async Task DispatchPcRoomAsync(byte selector, byte index)
    {
        outbound.Clear();
        var registration = Services.GetServices<GameMessageDecoderRegistration>().Single(row => row.Selector == 1 && row.Type == 0x0279);
        var decoder = (IGameMessageDecoder)Services.GetRequiredService(registration.DecoderType);
        var message = decoder.Decode(new(1, 0x0279, 0, 1), [selector, index]);
        Assert.NotNull(message);
        await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), message, default);
        Assert.DoesNotContain(SelectedFrames, frame => frame[0] == 1 && Opcode(frame) == 0x0279);
    }

    internal async Task RunPcRoomTickAsync()
    {
        outbound.Clear();
        await Get<ICommandBus>().SendInternalAsync(
            new ScheduledGameplayTaskCommand(PcRoomTimePointTick.TaskId, new() { Requested = Now }, 1),
            new(GameplayCallSource.Timer, GameplayCallChain.NewRoot(GameplayCallSource.Timer), "test:pcroom"), default);
    }

    internal async Task ReturnForPcRoomAsync()
    {
        Assert.True(await Get<ICommandBus>().SendAsync(new GameReturnToSelectionCommand(new(Connection), new(new(1, 7, 0, 1)))));
        session = null;
    }

    internal Task<MailAsset.Stackable[]> PcRoomMailItemsAsync() => WriteAsync(async () =>
        (await Get<IMailboxDomainService>().InboxAsync(new(1), default))
            .SelectMany(mail => mail.Attachments).Select(attachment => attachment.Asset).OfType<MailAsset.Stackable>().ToArray());

    internal Task BlockPcRoomMailAsync(bool block) => host.ExecuteAsync(block
        ? "CREATE TRIGGER fixture_mail_failure BEFORE INSERT ON mailbox_messages BEGIN SELECT RAISE(ABORT, 'fixture mail failure'); END;"
        : "DROP TRIGGER fixture_mail_failure;");
}
