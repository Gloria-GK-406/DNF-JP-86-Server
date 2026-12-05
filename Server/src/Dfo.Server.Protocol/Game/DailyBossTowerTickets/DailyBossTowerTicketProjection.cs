using System.Buffers.Binary;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.DailyBossTowerTickets;

internal sealed record DailyBossTowerTicketProgressMessage(DailyBossTowerTicketProgress Progress)
    : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x0434;

    internal override byte[] EncodeBody()
    {
        // Five u32 fields followed by a u32-length-prefixed blob. This event uses the first three fields.
        var body = new byte[24];
        BinaryPrimitives.WriteInt32LittleEndian(body, DailyBossTowerTicketProgress.EventId);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), Progress.Clears);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), Progress.ClaimedFlags);
        return body;
    }
}

internal sealed class DailyBossTowerTicketClientParticipant(IDailyBossTowerDomainService activity) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        var anchor = context switch
        {
            ManagedEventClientContext.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged { EventId: DailyBossTowerTicketProgress.EventId } }
                => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientContext.TownReturn { OwnState: true } => ManagedEventClientAnchor.AfterTownReturn,
            _ => (ManagedEventClientAnchor?)null,
        };
        if (anchor is not { } placement
            || await activity.ReadTicketProgressAsync(context.Session.CharacterId, context.At, ct).ConfigureAwait(false) is not { } state)
            return [];
        return [new(placement, [new DailyBossTowerTicketProgressMessage(state)])];
    }
}

internal sealed record DailyBossTowerTicketUpdate(DailyBossTowerTicketClaimResponse? Response = null, ItemDeliveryReceipt? Delivery = null)
    : INotification<DailyBossTowerTicketUpdate>;

internal sealed class DailyBossTowerTicketProgressSubscriber(IEventService events) : IDomainEventSubscriber<DailyBossTowerTicketProgressChanged>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<DailyBossTowerTicketProgressChanged> message, CancellationToken ct) =>
        _ = await events.ProjectAsync(new NotificationAudience.TheseCharacters([message.Payload.CharacterId]),
            new DailyBossTowerTicketUpdate(), ct).ConfigureAwait(false);
}

internal sealed class DailyBossTowerTicketUpdateHandler(ISelectedSessionDomainService sessions, IDailyBossTowerDomainService activity,
    ICharacterInventoryEntryDomainService inventories, IAccountInventoryEntryDomainService accounts, TimeProvider clock)
    : INotificationHandler<DailyBossTowerTicketUpdate>
{
    public async ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        DailyBossTowerTicketUpdate notice, CancellationToken ct)
    {
        if (!sessions.TryGetInWorld(recipient.ConnectionId, out var session) || session.CharacterId != recipient.CharacterId
            || recipient.ExpectedSession is { } expected && expected != session)
            return [];

        var now = clock.GetUtcNow();
        var messages = new List<IServerNetworkMessage>();
        if (notice.Response is { } response)
            messages.Add(response);
        if (notice.Delivery is { } delivery)
        {
            var inventory = await inventories.ReadCurrentAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false);
            var account = await accounts.LoadAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false);
            foreach (var space in delivery.Inventory.Select(addition => A21InventoryLayout.ToGameSlot(addition.Slot).Space).Distinct())
                messages.Add(new InventoryFullSnapshotMessage(inventory.Containers.Single(x => x.ContainerType == space), inventory, account, now));
            messages.Add(new GameServerNoticeMessage("已领取 1 张领主之塔邀请函，已放入背包。", GameServerNoticeModes.ChatLine));
        }
        if (await activity.ReadTicketProgressAsync(session.CharacterId, now, ct).ConfigureAwait(false) is { } state)
            messages.Add(new DailyBossTowerTicketProgressMessage(state));
        return sessions.IsInWorld(session) ? messages : [];
    }
}
