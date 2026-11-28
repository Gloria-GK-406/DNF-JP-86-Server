using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.CustomizeSkillCommands;

internal sealed record CustomizeSkillCommandsRequest(GameMessageMetadata Metadata,
    IReadOnlyList<SkillCommandChange> Changes) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameCustomizeSkillCommands;
}

internal sealed class CustomizeSkillCommandsDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.IsEmpty)
            throw new InvalidDataException("SKILL_COMMAND_CUSTOMIZING requires a record count.");

        var changes = new SkillCommandChange[body[0]];
        body = body[1..];
        for (var index = 0; index < changes.Length; index++)
        {
            if (body.Length < 3 || body.Length - 3 < body[2])
                throw new InvalidDataException("SKILL_COMMAND_CUSTOMIZING contains a truncated record.");

            var keyCount = body[2];
            changes[index] = new(BinaryPrimitives.ReadUInt16LittleEndian(body), body.Slice(3, keyCount).ToArray());
            body = body[(3 + keyCount)..];
        }

        if (!body.IsEmpty)
            throw new InvalidDataException("SKILL_COMMAND_CUSTOMIZING contains bytes after its last record.");
        return new CustomizeSkillCommandsRequest(metadata, Array.AsReadOnly(changes));
    }
}

internal sealed record CustomizeSkillCommandsResponse(bool Success) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameCustomizeSkillCommands;
}

internal sealed class CustomizeSkillCommandsEncoder : GameCmdMessageEncoder<CustomizeSkillCommandsResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CustomizeSkillCommandsResponse message) =>
        OnePayload(message, message.Success ? new byte[] { 1 } : new byte[] { 0, 0xfd });
}

internal sealed class CustomizeSkillCommandsHandler(ICommandBus commands)
    : ClientMessageHandler<CustomizeSkillCommandsRequest>, IProtocolCommandMessageHandler<GameCustomizeSkillCommands>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context,
        CustomizeSkillCommandsRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameCustomizeSkillCommands(context, message), ct).ConfigureAwait(false);
}

internal static class CustomizeSkillCommandsRegistration
{
    internal static IServiceCollection AddCustomizeSkillCommandsSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<CustomizeSkillCommandsDecoder>(ClientMessageType.GameCustomizeSkillCommands);
        services.AddGameCmdMessageEncoder<CustomizeSkillCommandsResponse, CustomizeSkillCommandsEncoder>();
        services.AddProtocolCommandHandler<GameCustomizeSkillCommands, bool, GameCustomizeSkillCommandsHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameCustomizeSkillCommands, typeof(CustomizeSkillCommandsRequest)));
        services.RegisterProtocolMessageHandler<CustomizeSkillCommandsHandler, CustomizeSkillCommandsRequest, GameCustomizeSkillCommands>(
            ClientMessageType.GameCustomizeSkillCommands);
        return services;
    }
}
