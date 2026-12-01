using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game;

internal static class RecentPartnerChannel
{
    public static async ValueTask<ushort> ResolveAsync(IChannelEntryDomainService channels, int port, CancellationToken ct)
    {
        var channel = await channels.ResolveAsync(port, ct).ConfigureAwait(false);
        return channel.ChannelId is >= 1 and <= ushort.MaxValue ? (ushort)channel.ChannelId : (ushort)0;
    }
}

internal sealed record RecentPartnerPresenceChanged(CharacterId Character, byte[]? DepartedName = null)
    : INotification<RecentPartnerPresenceChanged>;

internal sealed class RecentPartnerPresenceHandler(
    ICharacterIdentityQueryDomainService identities,
    ISelectedSessionDomainService sessions,
    IChannelEntryDomainService channels) : INotificationHandler<RecentPartnerPresenceChanged>
{
    public async ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        RecentPartnerPresenceChanged notification, CancellationToken ct)
    {
        if (recipient.CharacterId == notification.Character) return [];
        if (notification.DepartedName is { } departed)
            return departed.Length is >= 1 and <= FriendListMessage.NameLimit ? [new RecentPartnerPresenceMessage(departed, 0)] : [];

        if (!sessions.TryGetInWorld(notification.Character, out var online)
            || !(await identities.ReadAsync([notification.Character], ct).ConfigureAwait(false)).TryGetValue(notification.Character, out var identity)
            || identity.Name.Length is < 1 or > FriendListMessage.NameLimit)
            return [];

        var channel = await RecentPartnerChannel.ResolveAsync(channels, online.ListenerPort, ct).ConfigureAwait(false);
        return [new RecentPartnerPresenceMessage(identity.Name, channel)];
    }
}

internal sealed record RecentPartnerPresenceMessage(byte[] Name, ushort Channel) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameRecentPartnerPresence;
}

internal sealed class RecentPartnerPresenceEncoder : GameNotiMessageEncoder<RecentPartnerPresenceMessage>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(RecentPartnerPresenceMessage message) =>
        OnePayload(message, EncodeBody(message));

    internal static byte[] EncodeBody(RecentPartnerPresenceMessage message)
    {
        using var body = new MemoryStream();
        using var writer = new BinaryWriter(body);
        writer.Write(1u);
        writer.Write(GameProtocol.ServerIndex);
        writer.Write((uint)message.Name.Length);
        writer.Write(message.Name);
        writer.Write(message.Channel);
        return body.ToArray();
    }
}
