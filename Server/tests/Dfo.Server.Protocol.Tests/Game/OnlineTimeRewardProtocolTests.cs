using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.OnlineTimeReward;
using Dfo.Server.Protocol.Tests.Outbox;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Tests.Game;

[Trait("Category", "Unit")]
public sealed class OnlineTimeRewardProtocolTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_paid_stay_sees_its_wallet_then_the_optional_notice(bool notice)
    {
        var sessions = TestSessions.Directory(out var state);
        var session = sessions.InWorld(state, new AccountId(7), new CharacterId(700), "c7");
        await using var delivery = CreateDelivery(sessions);
        delivery.Connect(session);
        await PublishAsync(delivery, session, notice);

        var messages = delivery.Messages(session.ConnectionId);
        Assert.Equal(notice ? 2 : 1, messages.Count);
        Assert.Equal(new AccountCeraBalances(17, 31, 8), Assert.IsType<CeraBalanceUpdateMessage>(messages[0]).Balances);
        if (notice)
        {
            var popup = Assert.IsType<GameServerNoticeMessage>(messages[1]);
            Assert.Equal(0, popup.Mode);
            Assert.Equal("在线奖励：获得 10 点券、30 代币。", popup.Text);
        }
    }

    [Fact]
    public async Task A_reward_for_a_departed_session_does_not_send_to_its_same_account_replacement()
    {
        var sessions = TestSessions.Directory(out var state);
        var session = sessions.InWorld(state, new AccountId(7), new CharacterId(700), "c7");
        TestGameplay.Run(() => sessions.ReleaseExact(session));
        var replacement = sessions.InWorld(state, session.AccountId, new CharacterId(701), "c8");
        await using var delivery = CreateDelivery(sessions);
        delivery.Connect(replacement);
        await PublishAsync(delivery, session, notice: true);
        Assert.Empty(delivery.Recorder.Entries);
    }

    [Theory]
    [InlineData(3, 0, "在线奖励：获得 3 点券。")]
    [InlineData(0, 4, "在线奖励：获得 4 代币。")]
    public void The_notice_names_only_what_was_paid(int cera, int token, string expected) =>
        Assert.Equal(expected, OnlineTimeRewardNoticeHandler.Text(cera, token));

    private static XoDelivery CreateDelivery(ISelectedSessionDomainService sessions) => new(configure: services =>
    {
        services.AddSingleton(sessions);
        services.AddSingleton<IAccountWalletDomainService>(new Wallet(new(17, 31, 8)));
        services.AddSingleton(TestRequired.Absent<ITownAreaDomainService>());
        services.AddEventDispatching();
        services.AddNotificationDispatching();
        services.AddNotificationHandler<AccountWalletChanged, AccountWalletChangedHandler>();
        services.AddOnlineTimeReward();
        services.AddOnlineTimeRewardSlice();
    });

    private static async Task PublishAsync(XoDelivery delivery, SelectedSessionIdentity session, bool notice)
    {
        var reward = new OnlineTimeRewardGranted(session.AccountId, session.CharacterId, session.ConnectionId.Value,
            session.ConnectionGeneration, 10, 30, notice);
        using var scope = delivery.Services.CreateScope();
        await delivery.RunAsync(() => scope.ServiceProvider.GetRequiredService<OnlineTimeRewardGrantedSubscriber>().HandleAsync(
            new DomainEventEnvelope<OnlineTimeRewardGranted>(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow,
                Guid.NewGuid(), reward), default).AsTask());
        await delivery.SettledAsync();
    }

    private sealed class Wallet(AccountCeraBalances balances) : IAccountWalletDomainService
    {
        public ValueTask<AccountCeraBalances?> ReadAsync(AccountId account, CancellationToken ct) => ValueTask.FromResult<AccountCeraBalances?>(balances);
        public ValueTask<WalletChange> AddAsync(AccountId account, AccountCurrency currency, int amount, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<WalletChange> SpendAsync(AccountId account, AccountCurrency currency, int amount, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<bool> TryApplyAsync(AccountId account, AccountCeraBalances expected, AccountCeraBalances next, CancellationToken ct) => throw new NotSupportedException();
    }
}
