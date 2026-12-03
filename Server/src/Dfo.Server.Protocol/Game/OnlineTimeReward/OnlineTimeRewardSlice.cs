using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.OnlineTimeReward;

internal sealed record OnlineTimeRewardNotice(int Cera, int TokenCera) : INotification<OnlineTimeRewardNotice>;

/// <summary>Shows a committed online-time payment to the session that earned it, if it is still in the world.</summary>
/// <remarks>Live only: a character who left before the delivery sees the new balance at the next login.</remarks>
internal sealed class OnlineTimeRewardGrantedSubscriber(ISelectedSessionDomainService sessions, IEventService notifications)
    : IDomainEventSubscriber<OnlineTimeRewardGranted>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<OnlineTimeRewardGranted> message, CancellationToken ct)
    {
        var paid = message.Payload;
        var owner = sessions.Find(paid.AccountId);
        if (owner is null || owner.CharacterId != paid.CharacterId || owner.ConnectionId.Value != paid.ConnectionId
            || owner.ConnectionGeneration != paid.ConnectionGeneration || !sessions.IsInWorld(owner)) return;
        var audience = new NotificationAudience.TheseSessions([owner]);
        var wallet = await notifications.ProjectAsync(audience, new AccountWalletChanged(paid.AccountId), ct)
            .ConfigureAwait(false);
        if (paid.Notice && wallet.Attempts.Any(attempt => attempt.RegistrationAccepted))
            await notifications.ProjectAsync(audience, new OnlineTimeRewardNotice(paid.Cera, paid.TokenCera), ct)
                .ConfigureAwait(false);
    }
}

internal sealed class OnlineTimeRewardNoticeHandler : INotificationHandler<OnlineTimeRewardNotice>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        OnlineTimeRewardNotice notice, CancellationToken token) =>
        ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>(
            [new GameServerNoticeMessage(Text(notice.Cera, notice.TokenCera))]);

    internal static string Text(int cera, int tokenCera)
    {
        var parts = new List<string>(2);
        if (cera > 0) parts.Add($"{cera} 点券");
        if (tokenCera > 0) parts.Add($"{tokenCera} 代币");
        return "在线奖励：获得 " + string.Join("、", parts) + "。";
    }
}

internal static class OnlineTimeRewardSliceRegistration
{
    internal static IServiceCollection AddOnlineTimeRewardSlice(this IServiceCollection services)
    {
        services.AddDomainSubscriber<OnlineTimeRewardGranted, OnlineTimeRewardGrantedSubscriber>(
            "activity.online-time-reward.notifications", DomainEventDeliveryPolicy.LiveOnly);
        services.AddNotificationHandler<OnlineTimeRewardNotice, OnlineTimeRewardNoticeHandler>();
        return services;
    }
}
