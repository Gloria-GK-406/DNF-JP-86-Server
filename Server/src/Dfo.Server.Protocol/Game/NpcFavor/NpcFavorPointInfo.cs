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
        const int baseEntrySize = 10;
        // The client replaces its entire table for each frame, so an oversized table cannot be split.
        var count = Math.Min(message.Entries.Count, byte.MaxValue);
        var body = new byte[1 + message.Entries.Take(count).Sum(entry => baseEntrySize + 2 * entry.Colors.Count)];
        body[0] = (byte)count;
        var offset = 1;
        for (var index = 0; index < count; index++)
        {
            var entry = message.Entries[index];
            var entrySize = baseEntrySize + 2 * entry.Colors.Count;
            var row = body.AsSpan(offset, entrySize);
            BinaryPrimitives.WriteInt32LittleEndian(row, entry.NpcId);
            BinaryPrimitives.WriteInt32LittleEndian(row[4..], entry.Points);
            row[8] = entry.GiftsUsed;
            NpcFavorDyePayload.WriteColors(row[9..], entry.Colors);
            offset += entrySize;
        }
        return OnePayload(message, body);
    }
}

internal static class NpcFavorPointInfoRegistration
{
    internal static void AddNpcFavorPointInfoSlice(this IServiceCollection services) =>
        services.AddGameNotiMessageEncoder<NpcFavorPointInfo, NpcFavorPointInfoEncoder>();
}
