using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Application.Tests.World.DungeonDepartureProtocolCharacterizationTests;

namespace Dfo.Server.Application.Tests.World;

/// <summary>
/// Spec-002 characterization: the three shared finishes every way of leaving an ordinary run adds after its domain
/// departure — removal from the delivery registry, the dungeon buff clear and its place in the frame order, and the
/// card presentation cancel — for L1 (EPLP leave), L2 (give up), L3 (leaving the party in a run), L7 (back to
/// village) and L10 (session departure on disconnect), "not done" cells included. Observed only through what
/// survives the restructure: <see cref="Dfo.Server.Protocol.Game.Dungeons.DungeonRunDeliveryRegistry"/>, a
/// recording decorator over <see cref="IDungeonCardPresentationControl"/> and the outbound frame sequence.
/// </summary>
/// <remarks>
/// Two L1 corners cannot be built through the entry (Spec "可达性说明"): the ending unit releasing others but not the
/// initiator, and the ending unit releasing nobody. The initiator's run comes from the same command and ending the
/// whole run releases every unreleased member, so neither occurs on one executor thread; their post-migration rule
/// is covered by the participant / driver tests of TASK-04.
/// The buff-bearing run is a guild dungeon with a party buff, set on the entered layout. A giant dragon card at entry
/// would need an earlier cleared giant dragon run to stage the card, which the entry checks before publishing.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class DungeonDepartureFinishCharacterizationTests
{
    private const ushort UserState = 0x03, PartyRoster = 0x09, PartyEndpoints = 0x0B, UserArea = 0x17, AreaUsers = 0x18,
        Weakness = 0x21, GiveUp = 0x2A, Eplp = 0x48, BackToVillage = 0x84, PartyRealtime = 0x99, LeaveParty = 0x0D;
    // ServerMessageType.GameCharacterBuffRemoved / GameCharacterDungeonBuffs.
    private const ushort BuffRemoved = 0x01E9, DungeonBuffs = 0x01EA;
    private const int GuildBuff = 2_400_017;

    /// <summary>Which dungeon buff the entered run carries.</summary>
    public enum Buff
    {
        /// <summary>An ordinary run: the clear has nothing to say.</summary>
        None,
        /// <summary>A guild dungeon with a party buff: every live member is told the buff is gone.</summary>
        Guild,
    }

    [Theory]
    [InlineData(Buff.None)] [InlineData(Buff.Guild)]
    public async Task L1_eplp_leave_removes_both_clears_ended_members_before_the_peer_decision_and_cancels_both_cards(Buff buff)
    {
        var cards = new CardRecorder();
        using var run = await EnterAsync(buff, cards);

        await run.WireAsync(Side.Leader, Eplp, [1, 2]);

        Assert.Equal(
            [
                .. Cleared(buff, Side.Leader), .. Cleared(buff, Side.Member),
                (Side.Member, Eplp), (Side.Leader, Eplp),
                (Side.Leader, UserState), (Side.Leader, UserArea), (Side.Leader, AreaUsers), (Side.Leader, Weakness),
                (Side.Member, UserState), (Side.Member, UserArea), (Side.Member, AreaUsers), (Side.Member, Weakness),
                (Side.Leader, PartyRoster), (Side.Member, PartyRoster), (Side.Leader, PartyRoster), (Side.Member, PartyRoster),
            ],
            run.Sequence());
        Assert.Empty(run.Deliveries.Find(run.RunId));
        Assert.Equal([Cancel(run.Leader, run), Cancel(run.Member, run)], cards.Calls);
    }

    [Theory]
    [InlineData(Buff.None, false)] [InlineData(Buff.None, true)]
    [InlineData(Buff.Guild, false)] [InlineData(Buff.Guild, true)]
    public async Task L2_give_up_removes_and_clears_only_the_giver_before_the_party_update_and_cancels_only_its_card(Buff buff, bool leaderGivesUp)
    {
        var cards = new CardRecorder();
        using var run = await EnterAsync(buff, cards);
        var (departing, remaining) = run.Split(leaderGivesUp);

        await run.WireAsync(departing, GiveUp, []);

        Assert.Equal(
            [
                .. Cleared(buff, departing),
                (departing, PartyRoster),
                .. PartyUpdate(remaining, hostChanged: leaderGivesUp),
                (departing, GiveUp), (departing, Weakness), (departing, UserState), (departing, UserArea), (departing, AreaUsers),
            ],
            run.Sequence());
        Assert.Equal([run.Session(remaining)], run.Deliveries.Find(run.RunId));
        Assert.Equal([Cancel(run.Session(departing), run)], cards.Calls);
    }

    [Theory]
    [InlineData(Buff.None, false)] [InlineData(Buff.None, true)]
    [InlineData(Buff.Guild, false)] [InlineData(Buff.Guild, true)]
    public async Task L3_leaving_the_party_in_a_run_removes_and_clears_the_leaver_before_the_party_update_without_a_card_cancel(Buff buff, bool leaderLeaves)
    {
        var cards = new CardRecorder();
        using var run = await EnterAsync(buff, cards);
        var (departing, remaining) = run.Split(leaderLeaves);

        await run.WireAsync(departing, LeaveParty, []);

        Assert.Equal(
            [.. Cleared(buff, departing), (departing, PartyRoster), .. PartyUpdate(remaining, hostChanged: leaderLeaves)],
            run.Sequence());
        Assert.Equal([run.Session(remaining)], run.Deliveries.Find(run.RunId));
        Assert.Empty(cards.Calls);
    }

    [Theory]
    [InlineData(Buff.None)] [InlineData(Buff.Guild)]
    public async Task L7_back_to_village_removes_both_and_clears_ended_members_before_the_ack_without_a_card_cancel(Buff buff)
    {
        // Same reachable construction as the protocol characterization: entry intents held together with the run.
        var cards = new CardRecorder();
        using var run = await EnterAsync(buff, cards);
        TestGameplay.Run(run.F.Services, () =>
        {
            var intents = run.F.Services.GetRequiredService<IDungeonEntryIntentDomainService>();
            intents.Record(run.Leader, DungeonEntryIntent.Interactive);
            intents.Record(run.Member, DungeonEntryIntent.Interactive);
        });

        await run.WireAsync(Side.Leader, BackToVillage, []);

        Assert.Equal(
            [
                .. Cleared(buff, Side.Leader), .. Cleared(buff, Side.Member),
                (Side.Leader, BackToVillage),
                (Side.Leader, UserState), (Side.Leader, UserArea), (Side.Leader, AreaUsers), (Side.Leader, Weakness),
                (Side.Member, UserState), (Side.Member, UserArea), (Side.Member, AreaUsers), (Side.Member, Weakness),
                (Side.Leader, PartyRoster), (Side.Member, PartyRoster), (Side.Leader, PartyRoster), (Side.Member, PartyRoster),
            ],
            run.Sequence());
        Assert.Empty(run.Deliveries.Find(run.RunId));
        Assert.Empty(cards.Calls);
    }

    [Theory]
    [InlineData(Buff.Guild, false)] [InlineData(Buff.Guild, true)]
    public async Task L10_disconnecting_removes_only_the_leaver_and_neither_clears_a_buff_nor_cancels_a_card(Buff buff, bool leaderDisconnects)
    {
        var cards = new CardRecorder();
        using var run = await EnterAsync(buff, cards);
        var (departing, remaining) = run.Split(leaderDisconnects);

        await run.F.Services.GetRequiredService<INetworkConnectionLifecycleDispatcher>()
            .DispatchDisconnectedAsync(run.Connection(departing), default);

        Assert.Equal(PartyUpdate(remaining, hostChanged: leaderDisconnects), run.Sequence());
        Assert.Equal([run.Session(remaining)], run.Deliveries.Find(run.RunId));
        Assert.Empty(cards.Calls);
    }

    private static Task<TwoMemberRun> EnterAsync(Buff buff, CardRecorder cards) =>
        TwoMemberRun.EnterAsync(
            layout: (_, _, layout) => buff == Buff.Guild
                ? layout with
                {
                    Mode = new DungeonRunMode.GuildDungeon(new(new GuildId(1), 1, GuildDungeonPeriod.At(DateTimeOffset.UnixEpoch)))
                    { PartyBuffId = GuildBuff },
                }
                : layout,
            services: cards.Install);

    /// <summary>The frames the departure's buff clear sends one side, per <see cref="Buff"/>.</summary>
    private static (Side, ushort)[] Cleared(Buff buff, Side side) =>
        buff == Buff.Guild ? [(side, BuffRemoved), (side, DungeonBuffs)] : [];

    /// <summary>
    /// What the remaining member is sent when the other leaves the party: realtime, endpoints and roster, preceded by
    /// a host-change roster when the leader was the one who left.
    /// </summary>
    private static (Side, ushort)[] PartyUpdate(Side remaining, bool hostChanged) =>
        [.. hostChanged ? new[] { (remaining, PartyRoster) } : [], (remaining, PartyRealtime), (remaining, PartyEndpoints), (remaining, PartyRoster)];

    private static CardCall Cancel(SelectedSessionIdentity session, TwoMemberRun run) =>
        new(nameof(IDungeonCardPresentationControl.Cancel), session.CharacterId, run.RunId);

    internal sealed record CardCall(string Operation, CharacterId Character, DungeonRunId Run);

    /// <summary>
    /// Replaces the production <see cref="IDungeonCardPresentationControl"/> with a decorator that records every
    /// request and forwards it to the original registration, so the producer still behaves as in production.
    /// </summary>
    internal sealed class CardRecorder
    {
        private readonly object gate = new();
        private readonly List<CardCall> calls = [];

        public IReadOnlyList<CardCall> Calls { get { lock (gate) return [.. calls]; } }

        public void Install(IServiceCollection services)
        {
            var original = services.Last(value => value.ServiceType == typeof(IDungeonCardPresentationControl));
            services.AddSingleton<IDungeonCardPresentationControl>(provider => new Recording(this, (IDungeonCardPresentationControl)(
                original.ImplementationFactory?.Invoke(provider)
                ?? original.ImplementationInstance
                ?? ActivatorUtilities.GetServiceOrCreateInstance(provider, original.ImplementationType!))));
        }

        private void Add(CardCall call) { lock (gate) calls.Add(call); }

        private sealed class Recording(CardRecorder recorder, IDungeonCardPresentationControl inner) : IDungeonCardPresentationControl
        {
            public void ScheduleAfterSettlement(SelectedSessionIdentity session, DungeonRunId runId)
            {
                recorder.Add(new(nameof(ScheduleAfterSettlement), session.CharacterId, runId));
                inner.ScheduleAfterSettlement(session, runId);
            }

            public void ScheduleAutoFlip(SelectedSessionIdentity session, DungeonRunId runId)
            {
                recorder.Add(new(nameof(ScheduleAutoFlip), session.CharacterId, runId));
                inner.ScheduleAutoFlip(session, runId);
            }

            public void Cancel(CharacterId characterId, DungeonRunId runId)
            {
                recorder.Add(new(nameof(Cancel), characterId, runId));
                inner.Cancel(characterId, runId);
            }
        }
    }
}
