using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

[Trait("Category", "Unit")]
public sealed class DepartureUncertaintyTests
{
    [Fact]
    public async Task Unknown_settlement_quarantines_exact_participants_and_cannot_be_repeated()
    {
        var close = new CloseRecorder();
        using var fixture = new ShopFixture(services =>
        {
            services.AddSingleton<IChannelEntryDomainService>(new StubChannelEntryPolicy());
            services.AddSingleton<INetworkConnectionCloser>(close);
            GhostSessionTestFlow.UseLiveBindings(services);
            services.AddSingleton<Probe>();
            services.AddSingleton<ISessionDepartureParticipant>(provider => provider.GetRequiredService<Probe>());
        });
        var services = fixture.Services;
        var leaver = fixture.Session;
        var peerConnection = new NetworkConnectionContext(new("departure-uncertainty-peer"), NetworkEndpointKind.Game, 10011);
        var state = services.GetRequiredService<OnlineStateRegistry>();
        var sessions = services.GetRequiredService<ISelectedSessionDomainService>();
        var runtime = services.GetRequiredService<IOnlineCharacterRuntimeDomainService>();
        var activities = services.GetRequiredService<CharacterActivityStore>();
        var safety = services.GetRequiredService<SelectedSessionSafety>();
        var departure = services.GetRequiredService<SessionDepartureCoordinator>();
        var probe = services.GetRequiredService<Probe>();

        await TestGameplay.RunAsync(services, async () =>
        {
            var online = state.RegisterConnection(peerConnection).OnlineUserId;
            state.Authenticate(online, new(2));
            var peer = SelectedSessionIdentity.Create(new(2), new(3), peerConnection.ConnectionId,
                state.GetRequiredUser(online).Generation, peerConnection.ListenerPort);
            sessions.Select(peer);
            sessions.EnterWorld(peer);
            probe.Leaver = leaver;
            probe.Peer = peer;
            activities.Hold(CharacterActivity.TradeUnaccepted, leaver, ActivityWrite.Immediate);

            var first = await Assert.ThrowsAsync<SessionDepartureFailure>(
                () => departure.DepartUngatedAsync(leaver, notifyOwner: false).AsTask());
            Assert.Contains(first.InnerExceptions, TransactionOutcomeUncertainException.Contains);
            Assert.True(sessions.StandingOf(peer)?.Fenced);
            Assert.True(safety.IsBlocked(peerConnection));
            Assert.Contains(close.Connections, connection => ReferenceEquals(connection, peerConnection));
            Assert.False(probe.RunAvailable);
            AssertSelectionEnded();

        });

        await GhostSessionTestFlow.RegisterAndSweepAsync(services, fixture.Connection, leaver with { });
        Assert.Equal(1, probe.SettlementAttempts);
        AssertSelectionEnded();


        void AssertSelectionEnded()
        {
            Assert.Null(sessions.StandingOf(leaver));
            Assert.Null(runtime.PositionOf(leaver));
            Assert.Equal(CharacterActivity.None, activities.Read(leaver, CharacterActivity.TradeUnaccepted));
        }
    }

    private sealed class Probe(IDomainTransactionAccessor transactions) : ISessionDepartureParticipant, ISessionDepartureAction
    {
        public SelectedSessionIdentity? Leaver { get; set; }
        public SelectedSessionIdentity? Peer { get; set; }
        public int SettlementAttempts { get; private set; }
        public bool RunAvailable { get; private set; } = true;

        public SessionDepartureSlot Slot => SessionDepartureSlots.IllusionTower;

        public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
        {
            if (capture.Session != Leaver) return ValueTask.FromResult<ISessionDepartureAction?>(null);
            capture.Affects(Peer!);
            return ValueTask.FromResult<ISessionDepartureAction?>(this);
        }

        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            SettlementAttempts++;
            transactions.Current!.Enlist(this, () => new UncertainCommit());
            return ValueTask.CompletedTask;
        }

        public void Quarantine() => RunAvailable = false;
    }

    private sealed class UncertainCommit : ITransactionParticipant
    {
        public bool CommitCanFail => false;
        public ValueTask PrepareAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
        public ValueTask CommitAsync(CancellationToken cancellationToken) => throw new IOException("Controlled commit failure.");
        public ValueTask RollbackAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    private sealed class CloseRecorder : INetworkConnectionCloser
    {
        public List<NetworkConnectionContext> Connections { get; } = [];

        public ValueTask RequestCloseAsync(NetworkConnectionId connectionId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("A settlement must close the captured physical connection.");

        public ValueTask RequestCloseExactAsync(NetworkConnectionContext connection, CancellationToken cancellationToken)
        {
            Connections.Add(connection);
            return ValueTask.CompletedTask;
        }
    }
}
