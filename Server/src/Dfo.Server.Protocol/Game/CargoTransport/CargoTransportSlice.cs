using System.Buffers.Binary;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.CargoTransport;

internal sealed record CargoTransportRequest(GameMessageMetadata Metadata, ushort StoneSlot, ushort SourceSlot,
    byte Mode, uint TargetRosterPosition, bool Valid = true) : IEffectSettlementRequest
{
    public ClientMessageType MessageType => ClientMessageType.GameCargoTransportStone;
    public ReplayProjectionNeeds MinimumReplayNeeds => ReplayProjectionNeeds.Inventory
        | (Mode == 1 ? ReplayProjectionNeeds.Pets : ReplayProjectionNeeds.None);
}

internal sealed class CargoTransportDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 9 && body[4] <= 1
            ? new CargoTransportRequest(metadata, BinaryPrimitives.ReadUInt16LittleEndian(body),
                BinaryPrimitives.ReadUInt16LittleEndian(body[2..]), body[4],
                BinaryPrimitives.ReadUInt32LittleEndian(body[5..]))
            : new CargoTransportRequest(metadata, 0, 0, 0, 0, Valid: false);
}

internal sealed record CargoTransportResponse(byte Error, ushort StoneSlot = 0, ushort SourceSlot = 0,
    ushort Remaining = 0, ushort Destination = 0, byte Mode = 0) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameCargoTransportStone;
}

internal sealed class CargoTransportEncoder : GameCmdMessageEncoder<CargoTransportResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CargoTransportResponse message) =>
        OnePayload(message, EncodeBody(message));

    internal static byte[] EncodeBody(CargoTransportResponse message)
    {
        if (message.Error != 0) return [0, message.Error];
        byte[] body = new byte[10];
        body[0] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(1), message.StoneSlot);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(3), message.SourceSlot);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(5), message.Remaining);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(7), message.Destination);
        body[9] = message.Mode;
        return body;
    }
}

internal sealed class CargoTransportHandler(ICommandBus commands)
    : ClientMessageHandler<CargoTransportRequest>, IProtocolCommandMessageHandler<GameCargoTransportCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context,
        CargoTransportRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameCargoTransportCommand(context, message), ct).ConfigureAwait(false);
}

internal static class CargoTransportRegistration
{
    internal static IServiceCollection AddCargoTransportSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<CargoTransportDecoder>(ClientMessageType.GameCargoTransportStone);
        services.AddGameCmdMessageEncoder<CargoTransportResponse, CargoTransportEncoder>();
        services.AddProtocolCommandHandler<GameCargoTransportCommand, bool, GameCargoTransportCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch],
            new ProtocolCommandMessageBinding(ClientMessageType.GameCargoTransportStone, typeof(CargoTransportRequest)));
        services.RegisterProtocolMessageHandler<CargoTransportHandler, CargoTransportRequest, GameCargoTransportCommand>(
            ClientMessageType.GameCargoTransportStone);
        return services;
    }
}
