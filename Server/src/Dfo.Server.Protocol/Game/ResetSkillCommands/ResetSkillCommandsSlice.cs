using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.ResetSkillCommands;

internal sealed record ResetSkillCommandsRequest(GameMessageMetadata Metadata) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameResetSkillCommands;
}

internal sealed class ResetSkillCommandsDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.IsEmpty
            ? new ResetSkillCommandsRequest(metadata)
            : throw new InvalidDataException("SKILL_COMMAND_ALL_DEFAULT has an empty body.");
}

internal sealed record ResetSkillCommandsResponse(bool Success) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameResetSkillCommands;
}

internal sealed class ResetSkillCommandsEncoder : GameCmdMessageEncoder<ResetSkillCommandsResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(ResetSkillCommandsResponse message) =>
        OnePayload(message, message.Success ? new byte[] { 1 } : new byte[] { 0, 0xfd });
}

internal sealed class ResetSkillCommandsHandler(ICommandBus commands)
    : ClientMessageHandler<ResetSkillCommandsRequest>, IProtocolCommandMessageHandler<GameResetSkillCommands>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, ResetSkillCommandsRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameResetSkillCommands(context, message), ct).ConfigureAwait(false);
}

internal static class ResetSkillCommandsRegistration
{
    internal static IServiceCollection AddResetSkillCommandsSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<ResetSkillCommandsDecoder>(ClientMessageType.GameResetSkillCommands);
        services.AddGameCmdMessageEncoder<ResetSkillCommandsResponse, ResetSkillCommandsEncoder>();
        services.AddProtocolCommandHandler<GameResetSkillCommands, bool, GameResetSkillCommandsHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameResetSkillCommands, typeof(ResetSkillCommandsRequest)));
        services.RegisterProtocolMessageHandler<ResetSkillCommandsHandler, ResetSkillCommandsRequest, GameResetSkillCommands>(
            ClientMessageType.GameResetSkillCommands);
        return services;
    }
}
