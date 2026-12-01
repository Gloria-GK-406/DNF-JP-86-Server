using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.UnitedFriend;

public sealed record GameRecentPartnerListCommand(NetworkDispatchContext Dispatch, RecentPartnerListRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class RecentPartnerListHandler(ICommandBus commands) : ClientMessageHandler<RecentPartnerListRequest>,
    IProtocolCommandMessageHandler<GameRecentPartnerListCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, RecentPartnerListRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameRecentPartnerListCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GameRecentPartnerListCommandHandler(
    ISelectedSessionDomainService sessions,
    ICharacterRelationQueryDomainService relations,
    ICharacterIdentityQueryDomainService identities,
    IChannelEntryDomainService channels,
    ICommandWorkUnits units,
    IGameCommandOutbox outbox) : ICommandHandler<GameRecentPartnerListCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameRecentPartnerListCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        IReadOnlyList<RecentPartnerEntry>? entries = null;
        if (command.Input.IsEmpty && sessions.FindByConnection(connection.ConnectionId) is { } requester
            && sessions.IsInWorld(requester))
        {
            var recipient = new SelectedSessionRecipient(requester, connection, command.Input.Metadata);
            entries = await units.ReadOnlyAsync(execution, new("ReadRecentPartners", [recipient]),
                token => ReadEntriesAsync(requester.CharacterId, token), ct).ConfigureAwait(false);
        }
        await outbox.RegisterCmdAsync(connection.ConnectionId, new RecentPartnerListResponse(entries), ct).ConfigureAwait(false);
        return entries is not null;
    }

    private async ValueTask<IReadOnlyList<RecentPartnerEntry>> ReadEntriesAsync(CharacterId owner, CancellationToken ct)
    {
        var history = await relations.ListAsync(owner, CharacterRelationKind.RecentPartner, ct).ConfigureAwait(false);
        if (history.Count == 0) return [];
        var live = await identities.ReadAsync([.. history.Select(row => row.Target)], ct).ConfigureAwait(false);
        var entries = new List<RecentPartnerEntry>(history.Count);
        foreach (var row in history.Reverse())
        {
            if (row.DungeonId is not (> 0) || !live.TryGetValue(row.Target, out var identity)
                || identity.Name.Length is < 1 or > FriendListMessage.NameLimit
                || identity.Level is < 0 or > byte.MaxValue || identity.Job < 0
                || identity.GrowType is < 0 or > 0x7f || row.Since.ToUnixTimeSeconds() is < 0 or > uint.MaxValue)
                continue;

            var channel = sessions.TryGetInWorld(row.Target, out var online)
                ? await RecentPartnerChannel.ResolveAsync(channels, online.ListenerPort, ct).ConfigureAwait(false)
                : (ushort)0;
            entries.Add(new(identity.Name, channel, (byte)identity.Level, (uint)identity.Job, (byte)identity.GrowType,
                (uint)row.DungeonId.Value, (uint)row.Since.ToUnixTimeSeconds()));
        }
        return entries;
    }
}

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
