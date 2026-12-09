using System.Buffers.Binary;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.AntonRaid;
using Dfo.Server.Protocol.Game.CharacterDeath;
using Dfo.Server.Protocol.Game.GuardianAltar;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Application.Tests.World.DungeonDepartureFinishCharacterizationTests;
using static Dfo.Server.Application.Tests.World.DungeonDepartureProtocolCharacterizationTests;
using Content = Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Application.Tests.World;

/// <summary>
/// Spec-002 characterization, second half: the three shared finishes — removal from the delivery registry, the
/// dungeon buff clear and its place in the frame order, and the card presentation cancel — for the departures
/// driven by timers, entry and raid commands: L4 (ordinary return timer), L5 (entering a new run leaves the old
/// one), L6 (entry abort), L8 (Anton raid member departure) and L9 (guardian altar return deadline), "not done"
/// cells included. Observed only through what survives the restructure:
/// <see cref="Dfo.Server.Protocol.Game.Dungeons.DungeonRunDeliveryRegistry"/>, the recording decorator over
/// <see cref="IDungeonCardPresentationControl"/> and the outbound frame sequence.
/// </summary>
/// <remarks>
/// Every path runs in the production container (<c>TwoMemberRun</c>) and is driven through a production
/// entry: the party wipe timer source for L4, the wire for L5 and L6, and the internal command bus for L8 and L9.
/// The handlers are never constructed here, so a change of their constructor parameters does not reach these tests.
/// The container only swaps what has no content without the archive: the ordinary entry routing (a fixed one-room
/// layout prepared through the real run store), the character skill points (the real service, as the archive
/// tests register it), and for L9 the guardian altar's <c>Find</c> (the altar stage itself needs the archive).
/// L6 injects its failure into the entry's state refresh, which runs after the new run is registered.
/// <list type="bullet">
/// <item>L4: the member granularity is built by keeping a frozen session that is no participant of the ending run
/// (a party wipe of the leader alone, with the member's session still registered).</item>
/// <item>L5: the session outside the old frozen audience is the member's own character under an older
/// generation, so the registry removal (by character) and the buff clear (by exact session) part ways.</item>
/// <item>L6: <c>RollbackEntry</c> has seven call sites that share one body; one reachable site (the delivery
/// preparation failure) stands for all of them.</item>
/// <item>L8 and L9: neither an Anton raid run nor a guardian altar run can carry a party buff, so their "no buff"
/// cells are pinned on a buff-bearing guild run wherever the path still reaches it (L8 with the departure unit
/// skipped, L9 with the return unit committed); the Anton raid run itself shows no buff frame either.</item>
/// </list>
/// </remarks>
[Trait("Category", "Unit")]
public sealed class DungeonDepartureCommandFinishCharacterizationTests
{
    private const ushort SelectDungeon = 0x10, UserState = 0x03, UserArea = 0x17, AreaUsers = 0x18, Weakness = 0x21,
        PartyRoster = 0x09, RestoredInventory = 0x0D;
    // ServerMessageType.GameCharacterBuffRemoved / GameCharacterDungeonBuffs.
    private const ushort BuffRemoved = 0x01E9, DungeonBuffs = 0x01EA;
    private const int GuildBuff = 2_400_017, NewDungeon = 145;

    // ---- L4 ordinary return timer --------------------------------------------------------------------------------

    [Fact]
    public async Task L4_return_removes_and_cancels_every_frozen_session_but_clears_only_the_ended_participant_before_its_return()
    {
        var cards = new CardRecorder();
        using var run = await TwoMemberRun.EnterAsync(party: false, layout: Guild, services: cards.Install);
        TestGameplay.Run(run.F.Services, () =>
        {
            // The member's session stays frozen for the run although the member is no participant of it.
            run.Deliveries.Register(run.RunId, [run.Leader, run.Member]);
            Wipe(run, run.Leader);
        });

        await ReturnAsync(run, cleared: false);

        Assert.Equal([.. Cleared(Side.Leader), .. Returned(Side.Leader)], run.Sequence());
        Assert.Empty(run.Deliveries.Find(run.RunId));
        Assert.Equal([Cancel(run.Leader, run), Cancel(run.Member, run)], cards.Calls);
        Assert.False(RunExists(run, run.RunId));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task L4_return_of_a_party_clears_every_ended_member_before_any_return_and_removes_and_cancels_both(bool cleared)
    {
        var cards = new CardRecorder();
        using var run = await TwoMemberRun.EnterAsync(layout: Guild, services: cards.Install);
        TestGameplay.Run(run.F.Services, () =>
        {
            if (cleared) OpenClearReturn(run);
            else Wipe(run, run.Leader, run.Member);
        });
        Assert.Equal([run.Leader, run.Member], run.Deliveries.Find(run.RunId));

        await ReturnAsync(run, cleared);

        Assert.Equal(
            [
                .. Cleared(Side.Leader), .. Cleared(Side.Member),
                .. Returned(Side.Leader), (Side.Leader, PartyRoster), (Side.Member, PartyRoster),
                .. Returned(Side.Member), (Side.Leader, PartyRoster), (Side.Member, PartyRoster),
            ],
            run.Sequence());
        Assert.Empty(run.Deliveries.Find(run.RunId));
        Assert.Equal([Cancel(run.Leader, run), Cancel(run.Member, run)], cards.Calls);
        Assert.False(RunExists(run, run.RunId));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task L4_return_that_ends_no_run_neither_removes_nor_clears_nor_cancels(bool cleared)
    {
        var cards = new CardRecorder();
        using var run = await TwoMemberRun.EnterAsync(layout: Guild, services: cards.Install);

        await ReturnAsync(run, cleared);

        Assert.Empty(run.Sequence());
        Assert.Equal([run.Leader, run.Member], run.Deliveries.Find(run.RunId));
        Assert.Empty(cards.Calls);
        Assert.True(RunExists(run, run.RunId));
    }

    // ---- L5 entering a new run leaves the old one ----------------------------------------------------------------

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public async Task L5_entering_a_new_run_clears_the_old_runs_frozen_sessions_before_the_entry_and_removes_every_entrant_without_a_card_cancel(
        bool memberFrozen)
    {
        var cards = new CardRecorder();
        var entries = new PreparedEntries();
        using var run = await TwoMemberRun.EnterAsync(layout: Guild,
            services: s => { cards.Install(s); entries.Install(s); SkillPoints(s); });
        var previous = run.RunId;
        if (!memberFrozen)
            // The old run froze an earlier generation of the member: same character, another session.
            TestGameplay.Run(run.F.Services, () => run.Deliveries.Register(previous,
                [run.Leader, run.Member with { ConnectionGeneration = run.Member.ConnectionGeneration - 1 }]));
        Assert.Equal([run.Leader.CharacterId, run.Member.CharacterId], run.Deliveries.Find(previous).Select(session => session.CharacterId));
        Intend(run);

        await run.WireAsync(Side.Leader, SelectDungeon, Body(NewDungeon));

        Assert.NotEqual(previous, entries.Last);
        Assert.Equal(
            [
                .. Cleared(Side.Leader), .. memberFrozen ? Cleared(Side.Member) : [],
                .. Entered(Side.Member), .. Entered(Side.Leader),
            ],
            run.Sequence());
        Assert.Empty(run.Deliveries.Find(previous));
        Assert.Equal([run.Leader, run.Member], run.Deliveries.Find(entries.Last));
        Assert.Empty(cards.Calls);
        Assert.False(RunExists(run, previous));
    }

    // ---- L6 entry abort ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public async Task L6_an_aborted_entry_removes_every_participant_from_the_new_run_and_neither_clears_nor_cancels(bool aborted)
    {
        var cards = new CardRecorder();
        var entries = new PreparedEntries { Shape = layout => Guild(default, default, layout) };
        var refresh = new FailingRefresh();
        using var run = await TwoMemberRun.EnterAsync(
            services: s => { cards.Install(s); entries.Install(s); SkillPoints(s); refresh.Install(s); });
        IReadOnlyList<SelectedSessionIdentity> registered = [];
        refresh.BeforeFailure = provider =>
        {
            registered = run.Deliveries.Find(entries.Last);
            if (aborted) return;
            // A member loads the room meanwhile: the entry revision moves on and the abort is refused.
            var runs = provider.DungeonRuns();
            Assert.NotNull(runs.TryMarkParticipantReady(run.Member.CharacterId, entries.Last, runs.Find(entries.Last)!.RoomVersion));
        };
        Intend(run);
        refresh.Armed = true;

        var error = await Record.ExceptionAsync(() => run.WireAsync(Side.Leader, SelectDungeon, Body(NewDungeon)).AsTask());

        Assert.NotNull(error);
        Assert.Equal([run.Leader, run.Member], registered);
        Assert.Empty(run.Sequence());
        Assert.Equal(aborted ? [] : [run.Leader, run.Member], run.Deliveries.Find(entries.Last));
        Assert.Empty(cards.Calls);
        Assert.Equal(!aborted, RunExists(run, entries.Last));
    }

    // ---- L8 Anton raid member departure ---------------------------------------------------------------------------

    [Fact]
    public async Task L8_departing_an_anton_raid_run_removes_the_member_and_neither_clears_nor_cancels()
    {
        var cards = new CardRecorder();
        using var run = await TwoMemberRun.EnterAsync(party: false, layout: Anton, services: cards.Install);
        Assert.Equal([run.Leader], run.Deliveries.Find(run.RunId));

        Assert.True(await DepartAsync(run));

        Assert.Equal(Returned(Side.Leader), run.Sequence());
        Assert.Empty(run.Deliveries.Find(run.RunId));
        Assert.Empty(cards.Calls);
        Assert.False(RunExists(run, run.RunId));
    }

    [Fact]
    public async Task L8_departing_a_deleted_run_still_removes_the_member()
    {
        var cards = new CardRecorder();
        using var run = await TwoMemberRun.EnterAsync(party: false, layout: Anton, services: cards.Install);
        Assert.True(run.F.InTransaction(() =>
            run.F.Services.GetRequiredService<IDungeonRunDepartureDomainService>().End(run.Leader.CharacterId, run.RunId)));
        Assert.Equal([run.Leader], run.Deliveries.Find(run.RunId));

        Assert.True(await DepartAsync(run));

        Assert.Equal(Returned(Side.Leader), run.Sequence());
        Assert.Empty(run.Deliveries.Find(run.RunId));
        Assert.Empty(cards.Calls);
    }

    [Fact]
    public async Task L8_departing_a_run_that_is_no_anton_raid_skips_the_unit_but_still_removes_the_member_without_clearing_its_buff()
    {
        var cards = new CardRecorder();
        using var run = await TwoMemberRun.EnterAsync(party: false, layout: Guild, services: cards.Install);
        Assert.Equal([run.Leader], run.Deliveries.Find(run.RunId));

        Assert.True(await DepartAsync(run));

        Assert.Empty(run.Sequence());
        Assert.Empty(run.Deliveries.Find(run.RunId));
        Assert.Empty(cards.Calls);
        Assert.True(RunExists(run, run.RunId));
    }

    // ---- L9 guardian altar return deadline -----------------------------------------------------------------------

    [Fact]
    public async Task L9_a_due_return_removes_the_member_after_its_unit_and_neither_clears_nor_cancels()
    {
        var cards = new CardRecorder();
        var altar = new FixedAltar();
        using var run = await TwoMemberRun.EnterAsync(party: false, layout: Guild,
            services: s => { cards.Install(s); altar.Install(s); SkillPoints(s); });
        var due = altar.Set(run.RunId, run.Leader, run.F.Clock.GetUtcNow().AddSeconds(-1));
        Assert.Equal([run.Leader], run.Deliveries.Find(run.RunId));

        Assert.Equal([run.Leader], await ReturnAltarAsync(run, due));

        Assert.Equal([(Side.Leader, RestoredInventory)], run.Sequence());
        Assert.Empty(run.Deliveries.Find(run.RunId));
        Assert.Empty(cards.Calls);
        Assert.False(RunExists(run, run.RunId));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task L9_a_return_that_does_not_happen_keeps_the_registry(bool unitRefused)
    {
        // Not yet due: the command returns before its unit. Refused: the leader still shares the run with a party
        // member, so the run's departure refuses them and the unit returns false.
        var cards = new CardRecorder();
        var altar = new FixedAltar();
        using var run = await TwoMemberRun.EnterAsync(party: unitRefused, layout: Guild,
            services: s => { cards.Install(s); altar.Install(s); SkillPoints(s); });
        var state = altar.Set(run.RunId, run.Leader, run.F.Clock.GetUtcNow().AddSeconds(unitRefused ? -1 : 1));
        var frozen = run.Deliveries.Find(run.RunId);

        Assert.Empty(await ReturnAltarAsync(run, state));

        Assert.Empty(run.Sequence());
        Assert.Equal(frozen, run.Deliveries.Find(run.RunId));
        Assert.Equal(unitRefused ? [run.Leader, run.Member] : [run.Leader], frozen);
        Assert.Empty(cards.Calls);
        Assert.True(RunExists(run, run.RunId));
    }

    // ---- drivers ---------------------------------------------------------------------------------------------------

    /// <summary>The timer source's own return of one run: the run command, then each returned member's projection.</summary>
    private static Task ReturnAsync(TwoMemberRun run, bool cleared) =>
        run.F.Services.GetRequiredService<DungeonPartyWipeService>().ReturnAsync(run.RunId, default, cleared).AsTask();

    private static async Task<bool> DepartAsync(TwoMemberRun run)
    {
        var departure = new AntonRaidMemberDeparture(run.RunId, run.Leader);
        TestGameplay.Run(run.F.Services, () =>
            run.F.Services.GetRequiredService<IAntonRaidDomainService>().QueueMemberDeparture(departure));
        return await run.F.Services.GetRequiredService<ICommandBus>()
            .SendInternalAsync(new DepartAntonRaidMemberCommand(departure), Origin("test:anton-raid-member-departure"));
    }

    private static async Task<IReadOnlyList<SelectedSessionIdentity>> ReturnAltarAsync(TwoMemberRun run, GuardianAltarRunState expected) =>
        await run.F.Services.GetRequiredService<ICommandBus>()
            .SendInternalAsync(new ReturnGuardianAltarCommand(expected), Origin("test:guardian-altar-return"));

    private static InternalCommandOrigin Origin(string label) =>
        new(GameplayCallSource.Timer, GameplayCallChain.NewRoot(GameplayCallSource.Timer), label, InternalCommandCancellation.BodyOnly);

    /// <summary>The leader's selection names the new dungeon, as the selection screen leaves it.</summary>
    private static void Intend(TwoMemberRun run) => TestGameplay.Run(run.F.Services, () =>
        run.F.Services.GetRequiredService<IDungeonEntryIntentDomainService>().Record(run.Leader, DungeonEntryIntent.Directed(NewDungeon)));

    private static byte[] Body(int dungeon)
    {
        var body = new byte[15];
        BinaryPrimitives.WriteInt32LittleEndian(body, dungeon);
        return body;
    }

    private static void Wipe(TwoMemberRun run, params SelectedSessionIdentity[] dead)
    {
        var runs = run.F.Services.DungeonRuns();
        foreach (var session in dead)
            Assert.NotNull(runs.TryMarkParticipantDead(session.CharacterId, run.RunId, runs.Find(run.RunId)!.RoomVersion));
        // The wipe deadline is set ten seconds after the scan that first sees the wipe: scanning ten seconds ago makes it due now.
        _ = runs.FindExpiredPartyWipes(run.F.Clock.GetUtcNow().AddSeconds(-10));
    }

    private static void OpenClearReturn(TwoMemberRun run)
    {
        var runs = run.F.Services.DungeonRuns();
        Assert.NotNull(runs.TryOpenClear(run.Leader.CharacterId, run.RunId, runs.Find(run.RunId)!.RoomVersion));
        var free = new ClearRewardCardFace(ClearRewardCardKind.Free, [new(0, null)], 1);
        var paid = new ClearRewardCardFace(ClearRewardCardKind.Paid, [new(0, null)], 2);
        foreach (var session in new[] { run.Leader, run.Member })
        {
            runs.FixClearRewardCards(session.CharacterId, run.RunId, free, paid, 3);
            Assert.NotNull(runs.CommitSettlement(runs.TryClaimSettlement(session.CharacterId, run.RunId)!));
            Assert.NotNull(runs.TryOpenCardLayout(session.CharacterId, run.RunId));
        }
        // The countdown is sixty seconds; starting it sixty-one seconds ago makes it due.
        runs.ScheduleClearReturn(run.Leader.CharacterId, run.RunId, run.F.Clock.GetUtcNow().AddSeconds(-61));
    }

    private static bool RunExists(TwoMemberRun run, DungeonRunId id) =>
        TestGameplay.Run(run.F.Services, () => run.F.Services.DungeonRuns().Find(id) is not null);

    // ---- expectations ----------------------------------------------------------------------------------------------

    private static (Side, ushort)[] Cleared(Side side) => [(side, BuffRemoved), (side, DungeonBuffs)];

    /// <summary>The town return each returned member is sent.</summary>
    private static (Side, ushort)[] Returned(Side side) =>
        [(side, UserState), (side, UserArea), (side, AreaUsers), (side, Weakness)];

    /// <summary>The new run's entry delivery to one member, pinned by type only; its bodies have tests of their own.</summary>
    private static (Side, ushort)[] Entered(Side side) =>
        [.. new ushort[] { 0x02, 0x02, 0x0F, 0x03, 0x1A, 0x1B, 0x19F, 0x1C, 0x1D, 0x24 }.Select(type => (side, type))];

    private static CardCall Cancel(SelectedSessionIdentity session, TwoMemberRun run) =>
        new(nameof(IDungeonCardPresentationControl.Cancel), session.CharacterId, run.RunId);

    private static DungeonLayout Guild(CharacterId leader, CharacterId member, DungeonLayout layout) =>
        layout with
        {
            Mode = new DungeonRunMode.GuildDungeon(new(new GuildId(1), 1, GuildDungeonPeriod.At(DateTimeOffset.UnixEpoch)))
            { PartyBuffId = GuildBuff },
        };

    private static DungeonLayout Anton(CharacterId leader, CharacterId member, DungeonLayout layout) =>
        layout with { Mode = new DungeonRunMode.AntonRaid(new(Guid.NewGuid(), 1, 1, 1, 0)) };

    // ---- container replacements ------------------------------------------------------------------------------------

    /// <summary>The production skill point service; the shop fixture's stand-in refuses the state refresh entries use.</summary>
    private static void SkillPoints(IServiceCollection services) =>
        services.AddSingleton<ICharacterSkillPointDomainService, Dfo.Server.Application.Characters.CharacterSkillPointDomainService>();

    private static void Replace<T>(IServiceCollection services, Func<IServiceProvider, T, T> decorate) where T : class
    {
        var original = services.Last(value => value.ServiceType == typeof(T));
        services.AddSingleton<T>(provider => decorate(provider, (T)(
            original.ImplementationFactory?.Invoke(provider)
            ?? original.ImplementationInstance
            ?? ActivatorUtilities.GetServiceOrCreateInstance(provider, original.ImplementationType!))));
    }

    /// <summary>
    /// Ordinary entry routing without archive content: the requested dungeon becomes a fixed one-room layout that
    /// the real run store prepares, and the handler goes on exactly as after a real layout resolution.
    /// </summary>
    private sealed class PreparedEntries
    {
        public Func<DungeonLayout, DungeonLayout>? Shape { get; init; }
        public DungeonRunId Last { get; private set; }

        public void Install(IServiceCollection services) =>
            services.AddSingleton<IDungeonEntryRoutingDomainService>(provider => new Routing(this, provider));

        private sealed class Routing(PreparedEntries owner, IServiceProvider provider) : IDungeonEntryRoutingDomainService
        {
            public DungeonEntryIntent? AuthorizeTownSelection(SelectedSessionIdentity session, int dungeonId,
                bool raidChannel, bool mirror, DungeonEntryIntent? selection) => selection;

            public ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext entry, CancellationToken ct)
            {
                var cell = new Content.MazeCell(0, 0);
                var layout = new DungeonLayout(entry.DungeonId, 0, 1, 1, cell, cell, 61000, 1,
                    new Dictionary<Content.MazeCell, Content.DungeonCellDefinition> { [cell] = Content.DungeonCellDefinition.Fixed(61000) });
                layout = owner.Shape?.Invoke(layout) ?? layout;
                var change = provider.GetRequiredService<IDungeonRunEntryDomainService>().PreparePartyEntry(entry.Participants, layout,
                    entry.Facts.Difficulty, DungeonCellSeed.CompleteEmpty(cell, 61000), DungeonRunId.New(),
                    provider.GetRequiredService<TimeProvider>().GetUtcNow());
                owner.Last = change.Run.RunId;
                var visits = entry.Participants.ToDictionary(value => value.CharacterId,
                    value => new DungeonRoomVisit(change.Run with { Participant = value }, true, [], [], 1));
                return ValueTask.FromResult(DungeonEntryAttempt.Accepted(new DungeonPartyEntry(layout, visits, change)));
            }
        }
    }

    /// <summary>Fails the next state refresh once armed: the entry has registered the new run and is preparing its delivery.</summary>
    private sealed class FailingRefresh
    {
        public bool Armed { get; set; }
        public Action<IServiceProvider>? BeforeFailure { get; set; }

        public void Install(IServiceCollection services) =>
            Replace<ICharacterStateProjectionDomainService>(services, (provider, inner) => new Refresh(this, provider, inner));

        private sealed class Refresh(FailingRefresh owner, IServiceProvider provider, ICharacterStateProjectionDomainService inner)
            : ICharacterStateProjectionDomainService
        {
            public ValueTask<SelectCharacterResult> RefreshAsync(SelectCharacterResult result, CancellationToken cancellationToken)
            {
                if (!owner.Armed) return inner.RefreshAsync(result, cancellationToken);
                owner.Armed = false;
                owner.BeforeFailure?.Invoke(provider);
                throw new InvalidOperationException("Characterization: the entry delivery preparation failed.");
            }
        }
    }

    /// <summary>Answers the altar's <c>Find</c> for one ended stage; everything else reaches the production altar.</summary>
    private sealed class FixedAltar
    {
        private GuardianAltarRunState? state;

        public GuardianAltarRunState Set(DungeonRunId run, SelectedSessionIdentity session, DateTimeOffset deadline) =>
            state = new(run, session, null!, default, GuardianAltarStatus.Lost, 0, 1, deadline, deadline, 0, 0, 0, 0, 0, [], 0,
                ImmutableDictionary<byte, DateTimeOffset>.Empty);

        public void Install(IServiceCollection services) =>
            Replace<IGuardianAltarDomainService>(services, (_, inner) => ProtocolAlgorithmFixture.Decorate(inner, (method, arguments) =>
                method.Name == nameof(IGuardianAltarDomainService.Find) && state is { } current
                    && arguments[0] is DungeonRunId id && id == current.RunId
                    ? (true, current) : (false, null)));
    }
}
