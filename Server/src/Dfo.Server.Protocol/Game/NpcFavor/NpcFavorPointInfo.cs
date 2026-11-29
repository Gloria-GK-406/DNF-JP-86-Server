using System.Buffers.Binary;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.NpcFavor;

internal sealed record NpcFavorPointInfo(IReadOnlyList<NpcFavorSnapshotEntry> Entries) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameNpcFavorPointInfo;
}

internal sealed class NpcFavorPointInfoEncoder : GameNotiMessageEncoder<NpcFavorPointInfo>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(NpcFavorPointInfo message)
    {
        const int entrySize = 10;
        // The client replaces its entire table for each frame, so an oversized table cannot be split.
        var count = Math.Min(message.Entries.Count, byte.MaxValue);
        var body = new byte[1 + entrySize * count];
        body[0] = (byte)count;
        for (var index = 0; index < count; index++)
        {
            var entry = message.Entries[index];
            var row = body.AsSpan(1 + index * entrySize, entrySize);
            BinaryPrimitives.WriteInt32LittleEndian(row, entry.NpcId);
            BinaryPrimitives.WriteInt32LittleEndian(row[4..], entry.Points);
            row[8] = entry.GiftsUsed;
            row[9] = 0;
        }
        return OnePayload(message, body);
    }
}

internal static class NpcFavorPointInfoRegistration
{
    internal static void AddNpcFavorPointInfoSlice(this IServiceCollection services) =>
        services.AddGameNotiMessageEncoder<NpcFavorPointInfo, NpcFavorPointInfoEncoder>();
}
