using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.OnlineUsers;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.CharacterSlotChange;

public sealed record ChangeCharacterSlotRequest(GameMessageMetadata Metadata,
    (uint Source, uint Destination)? Positions) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameChangeCharacterSlot;
}

internal sealed class ChangeCharacterSlotDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new ChangeCharacterSlotRequest(metadata, body.Length == 2 * sizeof(uint)
            ? (BinaryPrimitives.ReadUInt32LittleEndian(body),
                BinaryPrimitives.ReadUInt32LittleEndian(body[sizeof(uint)..]))
            : null);
}

internal sealed record ChangeCharacterSlotResponse(bool Swapped) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameChangeCharacterSlot;
}

internal sealed class ChangeCharacterSlotResponseEncoder : GameCmdMessageEncoder<ChangeCharacterSlotResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(ChangeCharacterSlotResponse message) =>
        OnePayload(message, message.Swapped ? GameCmdEnvelope.Accept() : GameCmdEnvelope.Refuse(0x13));
}

public sealed record GameChangeCharacterSlotCommand(NetworkDispatchContext Dispatch, ChangeCharacterSlotRequest Request)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Request;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Request.Metadata);
}

public sealed class ChangeCharacterSlotHandler(ICommandBus commands)
    : ClientMessageHandler<ChangeCharacterSlotRequest>, IProtocolCommandMessageHandler<GameChangeCharacterSlotCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context,
        ChangeCharacterSlotRequest message, CancellationToken cancellationToken) =>
        _ = await commands.SendAsync(new GameChangeCharacterSlotCommand(context, message), cancellationToken)
            .ConfigureAwait(false);
}

internal sealed class GameChangeCharacterSlotCommandHandler(
    IOnlineUserQueryDomainService users,
    ISelectedSessionDomainService sessions,
    ICharacterRosterDomainService roster,
    ICommandWorkUnits workUnits,
    IGameCommandOutbox outbox) : ICommandHandler<GameChangeCharacterSlotCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context,
        GameChangeCharacterSlotCommand command, CancellationToken cancellationToken)
    {
        if (GameRequestFreshness.IsStale(command.Request.Metadata))
            return false;

        var connection = command.Dispatch.Connection.ConnectionId;
        var swapped = false;
        if (command.Request.Positions is { } positions
            && users.TryGetByConnection(connection, out var user)
            && user is { State: OnlineUserState.Authenticated, AccountId: { } account }
            && sessions.Find(account) is null)
        {
            swapped = await workUnits.WriteAsync(context, new("change-character-slot", []),
                (_, ct) => roster.SwapRosterPositionsAsync(account, positions.Source, positions.Destination, ct),
                cancellationToken).ConfigureAwait(false);
        }

        await outbox.RegisterCmdAsync(connection, new ChangeCharacterSlotResponse(swapped), cancellationToken)
            .ConfigureAwait(false);
        return swapped;
    }
}

internal static class CharacterSlotChangeRegistration
{
    internal static void AddCharacterSlotChangeSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<ChangeCharacterSlotDecoder>(ClientMessageType.GameChangeCharacterSlot);
        services.AddGameCmdMessageEncoder<ChangeCharacterSlotResponse, ChangeCharacterSlotResponseEncoder>();
        services.AddProtocolCommandHandler<GameChangeCharacterSlotCommand, bool, GameChangeCharacterSlotCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameChangeCharacterSlot, typeof(ChangeCharacterSlotRequest)));
        services.RegisterProtocolMessageHandler<ChangeCharacterSlotHandler, ChangeCharacterSlotRequest, GameChangeCharacterSlotCommand>(
            ClientMessageType.GameChangeCharacterSlot);
    }
}
