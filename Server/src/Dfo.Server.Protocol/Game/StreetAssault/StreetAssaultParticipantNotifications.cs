using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.StreetAssault;

internal sealed record StreetAssaultParticipantFrames(IReadOnlyList<IGameServerMessage> Messages)
    : INotification<StreetAssaultParticipantFrames>;

internal sealed class StreetAssaultParticipantFramesHandler : INotificationHandler<StreetAssaultParticipantFrames>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        StreetAssaultParticipantFrames notification, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>(notification.Messages);
}

internal static class StreetAssaultParticipantDelivery
{
    internal static ValueTask<NotificationDelivery> PublishAsync(ICommandProjections projections,
        IReadOnlyList<SelectedSessionIdentity> audience, IReadOnlyList<IGameServerMessage> messages, CancellationToken ct) =>
        projections.ProjectAsync(new NotificationAudience.TheseSessions(audience),
            new StreetAssaultParticipantFrames(messages), ct);
}
