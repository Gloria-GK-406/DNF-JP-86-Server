using System.Buffers.Binary;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Execution.Outbox;
using Dfo.Server.Application.Pvp;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.PvpRoom;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

[Trait("Category", "Unit")]
public sealed class DuelDepartureRecoveryTests
{
    [Fact]
    public async Task Party_invite_after_relogin_ignores_the_rolled_back_duel_seat()
    {
        var fault = new DepartureFault();
        using var world = World(fault);
        var (old, guest) = await LeaveRolledBackSeatAsync(world, fault);
        var next = world.Reconnect(old);
        var inviter = world.Join();
        await ReadyAsync(world, guest);
        Assert.NotNull(world.Get<IPvpRoomDomainService>().FindSeated(old.CharacterId));
        Assert.Null(world.Get<IPartyAdmissionDomainService>().SeatConflict(inviter, next));

        const ushort requestPeer = 0x0A;
        var body = new byte[7];
        BinaryPrimitives.WriteUInt16LittleEndian(body, next.WireUserId);
        await world.WireAsync(inviter, requestPeer, body);
        Assert.True(world.Run(() => world.Get<IPartyService>()
            .AcceptInvite(TownAdmissionCharacterizationWorld.PartyCharacter(next),
                TownAdmissionCharacterizationWorld.PartyCharacter(inviter)).Succeeded));
    }

    [Theory]
    [InlineData("audience")]
    [InlineData("single")]
    [InlineData("required")]
    [InlineData("best-effort")]
    public async Task Removed_duel_connection_is_discovered_through_normal_outbound(string path)
    {
        var fault = new DepartureFault();
        using var world = World(fault);
        var (old, guest) = await LeaveRolledBackSeatAsync(world, fault);
        var room = world.Get<IPvpRoomDomainService>().FindSeated(old.CharacterId)!;
        var frame = new PvpReadyStateMessage(room.SeatOf(guest.CharacterId)!.Value, true);
        var mailbox = world.Get<GhostSessionMailbox>();
        Assert.Empty(world.Run(mailbox.Take));

        if (path == "audience")
        {
            const ushort setPvpReadyState = 0x35;
            await world.WireAsync(guest, setPvpReadyState, [1]);
            Assert.True(world.Get<IPvpRoomDomainService>().FindSeated(guest.CharacterId)!.Members
                .Single(member => member.Member.Session == guest).Member.Ready);
        }
        else
        {
            var outbox = world.Get<IGameCommandOutbox>();
            await TestGameplay.RunAsync(world.Services, async () =>
            {
                switch (path)
                {
                    case "single":
                        Assert.False(await world.Get<OutboxNetworkMessageSender>().RegisterSessionWithOutcomeAsync(old, frame, default));
                        break;
                    case "required":
                        await outbox.RegisterSessionExplicitAsync(old, new([frame], []), default);
                        break;
                    default:
                        await outbox.RegisterExplicitAsync(guest.ConnectionId, new([], [GameExplicitMessageTarget.ForSession(old, [frame])]), default);
                        break;
                }
            });
        }

        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        Assert.True(await mailbox.WaitAsync(budget.Token));
        Assert.True(await world.Get<ICommandBus>().SendInternalAsync(new SweepGhostSessionsCommand(),
            new(GameplayCallSource.Lifecycle, GameplayCallChain.NewRoot(GameplayCallSource.Lifecycle), "test:duel-ghost")));
        Assert.Null(world.Get<IPvpRoomDomainService>().FindSeated(old.CharacterId));
        Assert.NotNull(world.Get<IPvpRoomDomainService>().FindSeated(guest.CharacterId));
        Assert.Equal(2, fault.Attempts);
        Assert.Empty(world.Run(mailbox.Take));
    }

    private static TownAdmissionCharacterizationWorld World(DepartureFault fault) => new(services =>
    {
        GhostSessionTestFlow.UseLiveBindings(services);
        services.AddSingleton<IPvpRoomDomainService>(provider =>
        {
            var rooms = provider.GetRequiredService<PvpRoomDomainService>();
            var transactions = provider.GetRequiredService<IDomainTransactionAccessor>();
            return ProtocolAlgorithmFixture.Decorate<IPvpRoomDomainService>(rooms, (method, args) =>
                method.Name == nameof(IPvpRoomDomainService.DepartAsync)
                    ? (true, fault.DepartAsync(rooms, transactions, (SelectedSessionIdentity)args[0]!,
                        (PvpDepartureReason)args[1]!, (CancellationToken)args[2]!))
                    : (false, null));
        });
    });

    private static async Task<(SelectedSessionIdentity Old, SelectedSessionIdentity Guest)> LeaveRolledBackSeatAsync(
        TownAdmissionCharacterizationWorld world, DepartureFault fault)
    {
        var old = world.Join(port: TownAdmissionCharacterizationWorld.DuelPort);
        var guest = world.Join(port: TownAdmissionCharacterizationWorld.DuelPort);
        var room = await world.Commit(() => world.SeatHere(old));
        await world.Commit(async () => Assert.IsType<PvpRoomOutcome.Changed>(
            await world.Get<IPvpRoomDomainService>().EnterAsync(guest, room.Number, null, default)));

        var connection = world.RemoveConnection(old);
        var failure = await Record.ExceptionAsync(() =>
            world.Get<INetworkConnectionLifecycleDispatcher>().DispatchDisconnectedAsync(connection, default).AsTask());
        Assert.NotNull(failure);
        Assert.Equal(DomainTransactionCompletion.ConfirmedRollback, fault.First!.Completion);
        Assert.NotNull(world.Get<IPvpRoomDomainService>().FindSeated(old.CharacterId));
        Assert.Null(world.Get<ISelectedSessionDomainService>().StandingOf(old));
        return (old, guest);
    }

    private static Task<PvpRoomOutcome.Changed> ReadyAsync(TownAdmissionCharacterizationWorld world, SelectedSessionIdentity guest) =>
        world.Commit(async () => Assert.IsType<PvpRoomOutcome.Changed>(
            await world.Get<IPvpRoomDomainService>().SetReadyAsync(guest, true, default)));

    private sealed class DepartureFault
    {
        public DomainTransaction? First { get; private set; }
        public int Attempts { get; private set; }

        public async ValueTask<PvpRoomOutcome> DepartAsync(IPvpRoomDomainService rooms, IDomainTransactionAccessor transactions,
            SelectedSessionIdentity session, PvpDepartureReason reason, CancellationToken token)
        {
            var outcome = await rooms.DepartAsync(session, reason, token);
            if (++Attempts == 1)
            {
                Assert.IsType<PvpRoomOutcome.Changed>(outcome);
                First = Assert.IsType<DomainTransaction>(transactions.Current);
                throw new IOException("Injected after staging the duel departure.");
            }
            return outcome;
        }
    }
}
