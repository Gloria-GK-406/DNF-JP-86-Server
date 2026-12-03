using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.SeaChase;

internal sealed class SeaChaseResultDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == sizeof(uint)
            ? new SeaChaseResultReport(metadata, BinaryPrimitives.ReadUInt32LittleEndian(body))
            : null;
}
