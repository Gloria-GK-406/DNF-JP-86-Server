using System.Buffers.Binary;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Commands;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.MercenaryInfo;

internal sealed class MercenaryInfoMessageDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new MercenaryInfoRequest(metadata);
}

public sealed class MercenaryInfoHandler(ICommandBus commands)
    : ClientMessageHandler<MercenaryInfoRequest>, IProtocolCommandMessageHandler<GameMercenaryInfoCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context,
        MercenaryInfoRequest message, CancellationToken cancellationToken) =>
        _ = await commands.SendAsync(new GameMercenaryInfoCommand(context, message), cancellationToken).ConfigureAwait(false);
}

internal sealed class MercenaryInfoResponseEncoder : GameCmdMessageEncoder<MercenaryInfoResponse>
{
    internal static byte[] Roster(AdventureGroupStanding adventureGroup, IReadOnlyList<MercenaryRosterEntry>? entries = null)
    {
        entries ??= [];
        var body = new byte[6 + entries.Sum(entry => 16 + entry.Name.Length)];
        body[0] = adventureGroup.Level;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1), adventureGroup.Point);
        body[5] = checked((byte)entries.Count);
        var offset = 6;
        foreach (var entry in entries)
        {
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(offset), entry.CharacterId);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(offset + 4), entry.Name.Length);
            entry.Name.CopyTo(body.AsSpan(offset + 8));
            offset += 8 + entry.Name.Length;
            body[offset] = entry.State;
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(offset + 1), entry.RemainingSeconds);
            body[offset + 5] = entry.Area;
            body[offset + 6] = entry.Period;
            offset += 8;
        }
        return body;
    }

    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(MercenaryInfoResponse message) =>
        OnePayload(message, GameCmdEnvelope.Accept(Roster(message.AdventureGroup, message.Entries)));
}
