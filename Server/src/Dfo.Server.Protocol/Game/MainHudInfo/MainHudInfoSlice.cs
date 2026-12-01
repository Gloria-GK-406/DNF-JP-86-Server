using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.MainHudInfo;

internal sealed record MainHudInfoRequest(GameMessageMetadata Metadata, byte[]? Payload) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameMainHudInfo;
}

internal sealed class MainHudInfoDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new MainHudInfoRequest(metadata, body.Length == MainHudSettings.PayloadLength ? body.ToArray() : null);
}

internal sealed record MainHudInfoResponse(byte[]? Payload) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameMainHudInfo;
}

internal sealed class MainHudInfoEncoder : GameCmdMessageEncoder<MainHudInfoResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(MainHudInfoResponse message) =>
        OnePayload(message, message.Payload is { } payload ? GameCmdEnvelope.Accept(payload) : GameCmdEnvelope.Refuse(0x04));
}

internal sealed class MainHudInfoHandler(ICommandBus commands)
    : ClientMessageHandler<MainHudInfoRequest>, IProtocolCommandMessageHandler<GameSaveMainHudInfoCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, MainHudInfoRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameSaveMainHudInfoCommand(context, message), ct).ConfigureAwait(false);
}

internal static class MainHudInfoRegistration
{
    internal static void AddMainHudInfoSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<MainHudInfoDecoder>(ClientMessageType.GameMainHudInfo);
        services.AddGameCmdMessageEncoder<MainHudInfoResponse, MainHudInfoEncoder>();
        services.RegisterProtocolMessageHandler<MainHudInfoHandler, MainHudInfoRequest, GameSaveMainHudInfoCommand>(ClientMessageType.GameMainHudInfo);
        services.AddProtocolCommandHandler<GameSaveMainHudInfoCommand, bool, GameSaveMainHudInfoCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameMainHudInfo, typeof(MainHudInfoRequest)));
    }
}
