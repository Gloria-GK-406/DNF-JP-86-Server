using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.HugePumpkin;

internal sealed record PumpkinInfoRequest(GameMessageMetadata Metadata) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameHugePumpkinInfo;
}

internal sealed record PumpkinHitRequest(GameMessageMetadata Metadata) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameHugePumpkinHit;
}

internal sealed class PumpkinInfoDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.IsEmpty ? new PumpkinInfoRequest(metadata) : throw new InvalidDataException("Pumpkin status requires an empty body.");
}

internal sealed class PumpkinHitDecoder : IGameMessageDecoder
{
    // The 18 bytes contain client context. One accepted click spends one server-owned axe.
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 18 ? new PumpkinHitRequest(metadata) : throw new InvalidDataException("Pumpkin attack requires 18 bytes.");
}

internal sealed record PumpkinResponse(HugePumpkinAction Action, HugePumpkinResult Result) : IGameCmdMessage
{
    public ServerMessageType MessageType => Action == HugePumpkinAction.Hit
        ? ServerMessageType.GameHugePumpkinHit : ServerMessageType.GameHugePumpkinInfo;
}

internal sealed class PumpkinResponseEncoder : GameCmdMessageEncoder<PumpkinResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(PumpkinResponse message)
    {
        var hit = message.Action == HugePumpkinAction.Hit;
        if (hit ? message.Result.Outcome != HugePumpkinOutcome.Hit : !message.Result.CanShowNativeStatus)
            return OnePayload(message, GameCmdEnvelope.Refuse(0));

        // A21 reads the command success byte, then copies three little-endian dwords.
        // Query uses dwords 1 and 2 as maximum/current HP. Hit uses dword 0 as result,
        // dword 1 as current HP and dword 2 as the critical-animation flag.
        Span<byte> payload = stackalloc byte[12];
        payload.Clear();
        BinaryPrimitives.WriteInt32LittleEndian(payload[4..], hit ? message.Result.RemainingHp : message.Result.MaximumHp);
        if (!hit)
            BinaryPrimitives.WriteInt32LittleEndian(payload[8..], message.Result.RemainingHp);
        return OnePayload(message, GameCmdEnvelope.Accept(payload));
    }
}

internal sealed record GamePumpkinInfoCommand(NetworkDispatchContext Dispatch, PumpkinInfoRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed record GamePumpkinHitCommand(NetworkDispatchContext Dispatch, PumpkinHitRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class PumpkinInfoHandler(ICommandBus commands) : ClientMessageHandler<PumpkinInfoRequest>,
    IProtocolCommandMessageHandler<GamePumpkinInfoCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, PumpkinInfoRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GamePumpkinInfoCommand(context, message), ct);
}

internal sealed class PumpkinHitHandler(ICommandBus commands) : ClientMessageHandler<PumpkinHitRequest>,
    IProtocolCommandMessageHandler<GamePumpkinHitCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, PumpkinHitRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GamePumpkinHitCommand(context, message), ct);
}

internal static class HugePumpkinSlice
{
    internal static IServiceCollection AddHugePumpkinSlice(this IServiceCollection services)
    {
        services.AddChatCommand<HugePumpkinChat>();
        services.AddGameCmdMessageDecoder<PumpkinInfoDecoder>(ClientMessageType.GameHugePumpkinInfo);
        services.AddGameCmdMessageDecoder<PumpkinHitDecoder>(ClientMessageType.GameHugePumpkinHit);
        services.AddGameCmdMessageEncoder<PumpkinResponse, PumpkinResponseEncoder>();
        services.AddProtocolCommandHandler<GamePumpkinInfoCommand, bool, GameHugePumpkinActions>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameHugePumpkinInfo, typeof(PumpkinInfoRequest)));
        services.AddProtocolCommandHandler<GamePumpkinHitCommand, bool, GameHugePumpkinActions>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameHugePumpkinHit, typeof(PumpkinHitRequest)));
        services.RegisterProtocolMessageHandler<PumpkinInfoHandler, PumpkinInfoRequest, GamePumpkinInfoCommand>(ClientMessageType.GameHugePumpkinInfo);
        services.RegisterProtocolMessageHandler<PumpkinHitHandler, PumpkinHitRequest, GamePumpkinHitCommand>(ClientMessageType.GameHugePumpkinHit);
        services.AddManagedEventClientParticipant<HugePumpkinDailyBuffProjection>(
            new(ManagedEventClientAnchor.EntryAfterSchedules, 60), new(ManagedEventClientAnchor.RefreshTail, 60));
        return services;
    }
}
