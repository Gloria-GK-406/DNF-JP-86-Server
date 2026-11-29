using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.CareerChange;

public interface ICareerChangeRequest : IClientNetworkMessage
{
    GameMessageMetadata Metadata { get; }
    byte GrowType { get; }
}

public sealed record CareerChangeBookRequest(GameMessageMetadata Metadata, ushort Slot, byte GrowType) : ICareerChangeRequest
{
    public ClientMessageType MessageType => ClientMessageType.GameCareerChangeBook;
}

public sealed record PaidCareerChangeRequest(GameMessageMetadata Metadata, byte GrowType) : ICareerChangeRequest
{
    public ClientMessageType MessageType => ClientMessageType.GamePaidCareerChange;
}

internal sealed class CareerChangeBookDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 3) throw new InvalidDataException("A21 career change book requires a 3-byte body.");
        return new CareerChangeBookRequest(metadata, BinaryPrimitives.ReadUInt16LittleEndian(body), body[2]);
    }
}

internal sealed class PaidCareerChangeDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 15) throw new InvalidDataException("A21 paid career change requires a 15-byte body.");
        // The native confirmation callback writes only offset 14 before passing the local buffer.
        return new PaidCareerChangeRequest(metadata, body[14]);
    }
}

internal sealed record CareerChangeReply(bool IsBook, CareerChangeResult Result) : IGameCmdMessage
{
    public ServerMessageType MessageType => IsBook ? ServerMessageType.GameCareerChangeBook : ServerMessageType.GamePaidCareerChange;
}

internal sealed class CareerChangeReplyEncoder : GameCmdMessageEncoder<CareerChangeReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CareerChangeReply message)
    {
        var result = message.Result;
        return OnePayload(message, message.IsBook ? BookBody(result.Status) : PaidBody(result));
    }

    private static byte[] BookBody(CareerChangeStatus status) => status == CareerChangeStatus.Changed
        ? [1] : [0, BookCode(status)];

    private static byte BookCode(CareerChangeStatus status) => status switch
    {
        CareerChangeStatus.Unadvanced => 0x13,
        CareerChangeStatus.SameCareer => 0x03,
        CareerChangeStatus.SourceMissing => 0x11,
        CareerChangeStatus.Trading => 0xD9,
        CareerChangeStatus.WrongPlace => 0x1E,
        CareerChangeStatus.AdvancementQuestCarried => 0x16,
        CareerChangeStatus.UnavailableCareer => 0x1B,
        CareerChangeStatus.InvalidState => 0x01,
        _ => 0x17,
    };

    private static byte[] PaidBody(CareerChangeResult result)
    {
        var response = new byte[6];
        response[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(response.AsSpan(1), result.Status switch
        {
            CareerChangeStatus.Changed => 0,
            CareerChangeStatus.Unadvanced => 0x13,
            CareerChangeStatus.InsufficientGold => 0x16,
            _ => 1,
        });
        response[5] = CareerChangeWire.Count(result.PaidChangeCount);
        return response;
    }
}

internal sealed record CharacterManageInfoMessage(CharacterCareerChangeState State) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameCharacterManageInfo;
}

internal sealed class CharacterManageInfoEncoder : GameNotiMessageEncoder<CharacterManageInfoMessage>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CharacterManageInfoMessage message)
    {
        var body = new byte[5];
        body[0] = CareerChangeWire.Count(message.State.PaidCount);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1), message.State.HighestLevel);
        return OnePayload(message, body);
    }
}

internal static class CareerChangeWire
{
    // A21 sign-extends the count. At this limit the native price is already at its final tier.
    internal static byte Count(int count) => checked((byte)Math.Min(count, sbyte.MaxValue));
}

public sealed class CareerChangeMessageHandler(ICommandBus commands)
    : ClientMessageHandler<ICareerChangeRequest>, IProtocolCommandMessageHandler<GameCareerChangeCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, ICareerChangeRequest message,
        CancellationToken ct) => _ = await commands.SendAsync(new GameCareerChangeCommand(context, message), ct).ConfigureAwait(false);
}
