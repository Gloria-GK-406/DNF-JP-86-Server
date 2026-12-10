using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.DungeonClear;
using Dfo.Server.Protocol.Game.LuckyCharacter;
using Dfo.Server.Protocol.Game.WeeklyAttendance;
using Dfo.Server.Testing;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

internal sealed partial class ManagedEventBaselineHost
{
    private string? csrf;

    public async Task<IReadOnlyList<string>> ConfigureAsGmAsync(string activity, EventEdit edit)
    {
        csrf ??= await host.SignInAsync();
        var change = Change(activity, EventOperation.Configure, (await ReadAsync(activity)).Revision, edit);
        outbound.Clear();
        using var response = await host.PostAsync("/api/gm/v1/events", csrf, change);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await Get<DomainEventDispatcher>().DrainOnceAsync("managed-event.refresh"));
        return RefreshFrames();
    }

    public async Task<IReadOnlyList<string>> ReconcileAsync(string activity, DateTimeOffset at)
    {
        Now = at;
        outbound.Clear();
        Assert.True(await WriteAsync(() => Get<IManagedEventLifecycleDomainService>()
            .ReconcileAsync(ids[activity], Now, default)));
        Assert.Equal(1, await Get<DomainEventDispatcher>().DrainOnceAsync("managed-event.activation-refresh"));
        return RefreshFrames();
    }

    public async Task SetDungeonParticipationAsync(bool inDungeon)
    {
        var owner = new DungeonParticipationOwner(DungeonParticipationMode.Ordinary, new Guid("00000000-0000-0000-0000-000000000086"));
        var participation = Get<IDungeonParticipationDomainService>();
        await WriteAsync(() =>
        {
            if (inDungeon)
                Assert.True(participation.TryClaim([Session.CharacterId], owner));
            else
                participation.Release(Session.CharacterId, owner);
            return ValueTask.FromResult(true);
        });
    }

    public async Task EnableLuckyBurningAsync()
    {
        if (session is null) await ConnectPlayerAsync();
        var request = new LuckyCharacterBurningRequest(new(1, 0x0233, 0, 1), Enabled: true);
        Assert.True(await Get<ICommandBus>().SendAsync(new GameLuckyCharacterBurningCommand(new(Connection), request)));
    }

    public async Task<IReadOnlyList<string>> ClaimAttendanceAsync(bool succeeds = true)
    {
        if (session is null) await ConnectPlayerAsync();
        outbound.Clear();
        var request = new WeeklyAttendanceRequest(new(1, 0x0441, 0, 1), new byte[14]);
        Assert.Equal(succeeds, await Get<ICommandBus>().SendAsync(new GameWeeklyAttendanceCommand(new(Connection), request)));
        return RefreshFrames(exclude: frame => frame[0] == 1 && Opcode(frame) == 0x0441);
    }

    public async Task<IReadOnlyList<string>> SettleClearAsync()
    {
        await SendClearResultAsync();
        // Play result, reward, experience and difficulty unlock belong to clear settlement itself.
        return RefreshFrames(exclude: frame => frame[0] == 0 && Opcode(frame) is 0x0022 or 0x0023 or 0x0025 or 0x0005);
    }

    internal async Task SendClearResultAsync(int dungeonId = 1, bool practice = false, bool repeatReport = false)
    {
        await PrepareSettlingRunAsync(dungeonId: dungeonId, practice: practice);
        await SendPreparedClearResultAsync();
        if (repeatReport)
        {
            var before = SelectedFrames.Count;
            var request = new SetPlayResultRequest(new(1, 0x002E, 0, 1), ClientRankPoint: 80);
            await Get<ICommandBus>().SendAsync(new GameSetPlayResultCommand(new(Connection), request));
            Assert.Equal(before, SelectedFrames.Count);
        }
    }

    private async Task SendPreparedClearResultAsync()
    {
        outbound.Clear();
        var request = new SetPlayResultRequest(new(1, 0x002E, 0, 1), ClientRankPoint: 80);
        Assert.True(await Get<ICommandBus>().SendAsync(new GameSetPlayResultCommand(new(Connection), request)));
        await DeliverClearFactsAsync();
    }

    /// <summary>
    /// Runs what follows a committed settlement: every subscriber of <see cref="DungeonClearSettled"/> in its own
    /// transaction, then the progress refresh those subscribers recorded.
    /// </summary>
    internal async Task DeliverClearFactsAsync()
    {
        var dispatcher = Get<DomainEventDispatcher>();
        foreach (var (group, subscribers) in Get<DomainEventRegistry>().Groups)
            if (subscribers.Any(subscriber => subscriber.PayloadType == typeof(DungeonClearSettled)))
                await dispatcher.DrainOnceAsync(group);
        await dispatcher.DrainOnceAsync("managed-event.progress-refresh");
    }

    private async Task<DungeonRunState> PrepareSettlingRunAsync(byte basisLevel = 86, int dungeonId = 1, bool practice = false, bool consumesFatigue = false, bool cleared = true)
    {
        var cell = new MazeCell(0, 0);
        const int mapId = 100;
        var layout = new DungeonLayout(dungeonId, 0, 1, 1, cell, cell, mapId, 86,
            new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(mapId) },
            BasisLevel: basisLevel, ConsumesFatigue: consumesFatigue) { IsPractice = practice };
        var run = await WriteAsync(() => ValueTask.FromResult(Get<IDungeonRunEntryDomainService>()
            .PreparePartyEntry([new(Session.AccountId, Session.CharacterId, 0, true)], layout,
                DungeonDifficulty.Normal, DungeonCellSeed.CompleteEmpty(cell, mapId), DungeonRunId.New(), Now).Run));
        if (!cleared) return run;

        TestGameplay.Run(Services, () =>
        {
            Assert.NotNull(Get<IDungeonRunSettlementDomainService>().TryOpenClear(
                Session.CharacterId, run.RunId, run.RoomVersion));
            var slots = Enumerable.Range(0, 5).Select(index => new ClearRewardCardSlot(index, null)).ToArray();
            Assert.NotNull(Get<IDungeonRunCardDomainService>().FixClearRewardCards(Session.CharacterId, run.RunId,
                new(ClearRewardCardKind.Free, slots, 0), new(ClearRewardCardKind.Paid, slots, 0), paidFlipCost: null));
        });
        return run;
    }

    private Task<DungeonRunState> PrepareClearAsync(int dungeonId = 1, bool practice = false, bool cleared = true, bool consumesFatigue = false) =>
        PrepareSettlingRunAsync(dungeonId: dungeonId, practice: practice, consumesFatigue: consumesFatigue, cleared: cleared);

    private Task SubmitClearAsync() => SendPreparedClearResultAsync();

    internal async Task RunClearCommandAsync(bool consumesFatigue)
    {
        await PrepareClearAsync(consumesFatigue: consumesFatigue);
        await SubmitClearAsync();
    }

    private sealed class NoGuildContributions : IGuildRedPacketRuleSource
    {
        public GuildRedPacketRules? Read() => null;
    }

    private sealed class ClearExperience : IExperienceCalculationDomainService
    {
        public ValueTask<ExperienceBreakdown> CalculateAsync(ExperienceCalculationContext context, byte level, CancellationToken ct)
        {
            Assert.IsType<ClearExperienceContext>(context);
            return ValueTask.FromResult(new ExperienceBreakdown(Base: 100));
        }
    }

    private IReadOnlyList<string> RefreshFrames(Func<byte[], bool>? exclude = null)
    {
        var frames = outbound.Entries.Where(entry => !entry.IsClose && entry.Connection.ConnectionId == Session.ConnectionId)
            .SelectMany(outbound.FramesOf)
            .Where(frame => exclude is null || !exclude(frame))
            .ToArray();
        Assert.True(frames.Count(frame => frame[0] == 0 && Opcode(frame) == 0x006C) == 1,
            "Expected one calendar frame in the refresh. " + string.Join("\n", host.Logs.Messages.TakeLast(35)));
        return frames.Select((frame, position) => FrameLine(position, frame)).ToArray();
    }
}
