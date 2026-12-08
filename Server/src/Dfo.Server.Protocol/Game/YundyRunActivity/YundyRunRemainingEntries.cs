using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;

namespace Dfo.Server.Protocol.Game.YundyRunActivity;

internal sealed record YundyRunRemainingEntries(byte Count) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameYundyRunRemainingEntries;
}

internal sealed class YundyRunRemainingEntriesEncoder : GameNotiMessageEncoder<YundyRunRemainingEntries>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(YundyRunRemainingEntries message)
    {
        var body = new byte[5];
        BinaryPrimitives.WriteInt32LittleEndian(body, YundyRun.DungeonId);
        body[4] = message.Count;
        return OnePayload(message, body);
    }
}

internal sealed class YundyRunClientParticipant(IYundyRunDomainService activity) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken ct)
    {
        var anchor = context switch
        {
            ManagedEventClientContext.Entry => ManagedEventClientAnchor.EntryAfterSchedules,
            ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged { EventId: YundyRun.ManagedEventId }
                or EventRefreshReason.EventSignal { EventId: YundyRun.ManagedEventId } } => ManagedEventClientAnchor.RefreshTail,
            ManagedEventClientContext.TownReturn { OwnState: true } => ManagedEventClientAnchor.AfterTownReturn,
            ManagedEventClientContext.TownAreaArrival => ManagedEventClientAnchor.AfterTownAreaArrival,
            _ => (ManagedEventClientAnchor?)null,
        };
        if (anchor is null || await activity.ReadRemainingEntriesAsync(context.Session.AccountId, context.At, ct).ConfigureAwait(false) is not { } count)
            return [];
        return [new(anchor.Value, [new YundyRunRemainingEntries(count)])];
    }
}
