using System.Buffers.Binary;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World.BossTower;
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

internal sealed record DailyBossTowerTicketUpdate(DateTimeOffset At, DailyBossTowerTicketClaimResponse? Response = null,
    ItemDeliveryReceipt? Delivery = null)
    : INotification<DailyBossTowerTicketUpdate>;

internal sealed class DailyBossTowerTicketProgressSubscriber(IEventService events, TimeProvider clock)
    : IDomainEventSubscriber<DailyBossTowerTicketProgressChanged>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<DailyBossTowerTicketProgressChanged> message, CancellationToken ct) =>
        _ = await events.ProjectAsync(new NotificationAudience.TheseCharacters([message.Payload.CharacterId]),
            new DailyBossTowerTicketUpdate(clock.GetUtcNow()), ct).ConfigureAwait(false);
}

internal sealed class DailyBossTowerTicketUpdateHandler(ISelectedSessionDomainService sessions, IDailyBossTowerDomainService activity)
    : INotificationHandler<DailyBossTowerTicketUpdate>
{
    public async ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        DailyBossTowerTicketUpdate notice, CancellationToken ct)
    {
        if (!sessions.TryGetInWorld(recipient.ConnectionId, out var session) || session.CharacterId != recipient.CharacterId
            || recipient.ExpectedSession is { } expected && expected != session)
            return [];

        var messages = new List<IServerNetworkMessage>();
        // The client derives its normal acquisition notice from the absolute slot count in 000E.
        messages.AddRange(ItemGrantWireProjection.InventoryFrames(notice.Delivery, notice.At));
        if (notice.Response is { } response)
            messages.Add(response);
        if (await activity.ReadTicketProgressAsync(session.CharacterId, notice.At, ct).ConfigureAwait(false) is { } state)
            messages.Add(new DailyBossTowerTicketProgressMessage(state));
        return sessions.IsInWorld(session) ? messages : [];
    }
}
