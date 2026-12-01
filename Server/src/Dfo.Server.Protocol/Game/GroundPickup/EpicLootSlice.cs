using System.Buffers.Binary;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Execution;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.GroundPickup;

internal static class EpicLootRegistration
{
    internal static void AddEpicLoot(this IServiceCollection services)
    {
        services.AddSingleton<EpicLootBallots>();
        services.AddSingleton<EpicLootDelivery>();
        services.AddGameNotiMessageEncoder<EpicLootWindow, EpicLootWindowEncoder>();
        services.AddGameNotiMessageEncoder<EpicLootResult, EpicLootResultEncoder>();
        services.AddGameCmdMessageEncoder<EpicLootChoiceResponse, EpicLootChoiceEncoder>();
        services.AddGameCmdMessageDecoder<EpicLootChoiceDecoder>(ClientMessageType.GameEpicLootChoice);
        services.AddProtocolCommandHandler<EpicLootChoiceCommand, bool, EpicLootCommands>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameEpicLootChoice, typeof(EpicLootChoiceRequest)));
        services.RegisterProtocolMessageHandler<EpicLootChoiceHandler, EpicLootChoiceRequest, EpicLootChoiceCommand>(
            ClientMessageType.GameEpicLootChoice);
        services.AddInternalCommandHandler<EpicLootTick, bool, EpicLootCommands>();
        services.AddTypedGameplayTimer<EpicLootTimer>();
    }
}

internal sealed record EpicLootChoiceRequest(GameMessageMetadata Metadata, byte Choice) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameEpicLootChoice;
}

internal sealed class EpicLootChoiceDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new EpicLootChoiceRequest(metadata, body.Length == 1 ? body[0] : byte.MaxValue);
}

internal sealed record EpicLootChoiceCommand(NetworkDispatchContext Dispatch, EpicLootChoiceRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class EpicLootChoiceHandler(ICommandBus commands)
    : ClientMessageHandler<EpicLootChoiceRequest>, IProtocolCommandMessageHandler<EpicLootChoiceCommand>
{
    protected override async ValueTask HandleMessageAsync(
        NetworkDispatchContext context, EpicLootChoiceRequest message, CancellationToken token) =>
        _ = await commands.SendAsync(new EpicLootChoiceCommand(context, message), token).ConfigureAwait(false);
}

internal sealed record EpicLootChoiceResponse(bool Accepted) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameEpicLootChoice;
}

internal sealed class EpicLootChoiceEncoder : GameCmdMessageEncoder<EpicLootChoiceResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(EpicLootChoiceResponse message) =>
        OnePayload(message, message.Accepted ? GameCmdEnvelope.Accept() : GameCmdEnvelope.Refuse(0x13));
}

internal sealed record EpicLootWindow(int ItemId) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameEpicLootWindow;
}

internal sealed class EpicLootWindowEncoder : GameNotiMessageEncoder<EpicLootWindow>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(EpicLootWindow message)
    {
        var body = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(body, message.ItemId);
        return OnePayload(message, body);
    }
}

internal sealed record EpicLootResult(bool Granted, byte MemberOrReason, ushort Drop, ushort Slot = 0) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameEpicLootResult;
}

internal sealed class EpicLootResultEncoder : GameNotiMessageEncoder<EpicLootResult>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(EpicLootResult message)
    {
        var body = new byte[message.Granted ? 9 : 6];
        body[0] = message.Granted ? (byte)1 : (byte)0;
        body[1] = message.MemberOrReason;
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(2), message.Drop);
        if (message.Granted)
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(7), message.Slot);
        return OnePayload(message, body);
    }
}

internal sealed record EpicLootTick : ICommand<bool>;

internal sealed class EpicLootTimer(ICommandBus commands, TimeProvider clock, ILogger<EpicLootTimer> logger)
    : TypedGameplayTimerSource(commands, logger)
{
    protected override string SourceName => "timer:EpicLoot";

    protected override async Task RunRoundAsync(GameplayCallChain root, CancellationToken token) =>
        _ = await SubmitAsync(new EpicLootTick(), root, SourceName, token).ConfigureAwait(false);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            await HostedAsync(stoppingToken).ConfigureAwait(false);
    }
}
