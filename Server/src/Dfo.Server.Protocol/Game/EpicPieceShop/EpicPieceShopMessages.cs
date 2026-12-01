using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.EpicPieceShop;

internal sealed record EpicPieceShopRequest(GameMessageMetadata Metadata, ClientMessageType MessageType,
    EpicPieceShopAction Action, bool IsValid, int TargetPieceId = 0) : IClientNetworkMessage;

internal sealed class EpicPieceShopDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        var type = (ClientMessageType)(0x0001_0000 | metadata.Type);
        return type switch
        {
            ClientMessageType.GameEpicPieceShopSelect when body.Length == sizeof(int) =>
                new EpicPieceShopRequest(metadata, type, EpicPieceShopAction.SelectTarget, true,
                    BinaryPrimitives.ReadInt32LittleEndian(body)),
            ClientMessageType.GameEpicPieceShopChange =>
                new EpicPieceShopRequest(metadata, type, EpicPieceShopAction.ChangeMaterials, body.IsEmpty),
            ClientMessageType.GameEpicPieceShopComplete =>
                new EpicPieceShopRequest(metadata, type, EpicPieceShopAction.Complete, body.IsEmpty),
            _ => new EpicPieceShopRequest(metadata, type, EpicPieceShopAction.SelectTarget, false),
        };
    }
}

internal sealed record EpicPieceShopReply(EpicPieceShopAction Action, bool Succeeded) : IGameCmdMessage
{
    public ServerMessageType MessageType => Action switch
    {
        EpicPieceShopAction.SelectTarget => ServerMessageType.GameEpicPieceShopSelect,
        EpicPieceShopAction.ChangeMaterials => ServerMessageType.GameEpicPieceShopChange,
        EpicPieceShopAction.Complete => ServerMessageType.GameEpicPieceShopComplete,
        _ => throw new ArgumentOutOfRangeException(nameof(Action)),
    };
}

internal sealed class EpicPieceShopReplyEncoder : GameCmdMessageEncoder<EpicPieceShopReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(EpicPieceShopReply message) =>
        OnePayload(message, message.Succeeded ? new byte[] { 1 } : new byte[] { 0, 0x13 });
}

internal sealed record EpicPieceShopAppearance : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameEpicPieceShopAppearance;
}

internal sealed class EpicPieceShopAppearanceEncoder : GameNotiMessageEncoder<EpicPieceShopAppearance>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(EpicPieceShopAppearance message) =>
        OnePayload(message, new byte[] { 1 });
}

internal sealed record EpicPieceShopMaterials(EpicPieceShopOffer Offer) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameEpicPieceShopMaterials;
}

internal sealed class EpicPieceShopMaterialsEncoder : GameNotiMessageEncoder<EpicPieceShopMaterials>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(EpicPieceShopMaterials message)
    {
        const int count = 5;
        var offer = message.Offer;
        if (offer.Materials.Length != count) throw new InvalidDataException("A21 requires five epic piece shop materials.");
        var body = new byte[1 + count * 8];
        body[0] = count;
        for (var index = 0; index < offer.Materials.Length; index++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1 + 8 * index), offer.Materials[index]);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(5 + 8 * index), offer.RequiredPerKind);
        }
        return OnePayload(message, body);
    }
}
