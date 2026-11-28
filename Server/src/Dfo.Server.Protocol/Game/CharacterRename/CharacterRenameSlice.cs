using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.CharacterRename;

public sealed record ActivateCharacterRenameCardRequest(GameMessageMetadata Metadata, ushort? Slot) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameActivateCharacterRenameCard;
}

public sealed record RenameCharacterRequest(GameMessageMetadata Metadata, byte RosterPosition, byte[]? OldName, byte[]? NewName)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameRenameCharacter;
}

internal sealed class ActivateCharacterRenameCardDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new ActivateCharacterRenameCardRequest(metadata, body.Length == sizeof(ushort) ? BinaryPrimitives.ReadUInt16LittleEndian(body) : null);
}

internal sealed class RenameCharacterDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (!CharacterNameField.TryRead(body, 1, out var oldName))
            return new RenameCharacterRequest(metadata, 0, null, null);
        var offset = 1 + CharacterNameField.LengthPrefixSize + oldName.Length;
        if (!CharacterNameField.TryRead(body, offset, out var newName, allowEmpty: true)
            || body.Length - offset - CharacterNameField.LengthPrefixSize - newName.Length != 1)
            return new RenameCharacterRequest(metadata, 0, null, null);
        return new RenameCharacterRequest(metadata, body[0], oldName, newName);
    }
}

internal sealed record ActivateCharacterRenameCardResponse(CharacterRenameCardStatus Status) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameActivateCharacterRenameCard;
}

internal sealed record RenameCharacterResponse(CharacterRenameStatus Status) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameRenameCharacter;
}

internal sealed class ActivateCharacterRenameCardEncoder : GameCmdMessageEncoder<ActivateCharacterRenameCardResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(ActivateCharacterRenameCardResponse message) =>
        OnePayload(message, message.Status switch
        {
            CharacterRenameCardStatus.Activated => GameCmdEnvelope.Accept(),
            CharacterRenameCardStatus.OutsideTown => GameCmdEnvelope.Refuse(0x13),
            _ => GameCmdEnvelope.Refuse(0x01),
        });
}

internal sealed class RenameCharacterEncoder : GameCmdMessageEncoder<RenameCharacterResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(RenameCharacterResponse message) =>
        OnePayload(message, message.Status switch
        {
            CharacterRenameStatus.Renamed => GameCmdEnvelope.Accept(),
            CharacterRenameStatus.NameTaken => GameCmdEnvelope.Refuse(0x18),
            CharacterRenameStatus.InvalidLength => GameCmdEnvelope.Refuse(0x01),
            CharacterRenameStatus.InvalidCharacters => GameCmdEnvelope.Refuse(0x9F),
            _ => GameCmdEnvelope.Refuse(0x02),
        });
}

public sealed record GameActivateCharacterRenameCardCommand(NetworkDispatchContext Dispatch, ActivateCharacterRenameCardRequest Request)
    : IProtocolCommand<CharacterRenameCardStatus>
{
    public IClientNetworkMessage Message => Request;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Request.Metadata);
}

public sealed record GameRenameCharacterCommand(NetworkDispatchContext Dispatch, RenameCharacterRequest Request)
    : IProtocolCommand<CharacterRenameStatus>
{
    public IClientNetworkMessage Message => Request;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Request.Metadata);
}

public sealed class ActivateCharacterRenameCardHandler(ICommandBus commands)
    : ClientMessageHandler<ActivateCharacterRenameCardRequest>, IProtocolCommandMessageHandler<GameActivateCharacterRenameCardCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context,
        ActivateCharacterRenameCardRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameActivateCharacterRenameCardCommand(context, message), ct).ConfigureAwait(false);
}

public sealed class RenameCharacterHandler(ICommandBus commands)
    : ClientMessageHandler<RenameCharacterRequest>, IProtocolCommandMessageHandler<GameRenameCharacterCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context,
        RenameCharacterRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameRenameCharacterCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GameActivateCharacterRenameCardCommandHandler(ISelectedSessionDomainService sessions,
    ICharacterRenameDomainService rename, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<GameActivateCharacterRenameCardCommand, CharacterRenameCardStatus>
{
    public async ValueTask<CharacterRenameCardStatus> HandleAsync(
        CommandExecutionContext context, GameActivateCharacterRenameCardCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection.ConnectionId;
        var status = CharacterRenameCardStatus.Unavailable;
        if (command.Request.Slot is >= 3 and <= 288 and (< 9 or >= 65) and var slot
            && sessions.TryGetInWorld(connection, out var session))
        {
            var address = A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, slot));
            status = await units.WriteAsync(context, new("activate-character-rename-card", []),
                (_, token) => rename.ActivateAsync(session, address, token), ct).ConfigureAwait(false);
        }
        await outbox.RegisterCmdAsync(connection, new ActivateCharacterRenameCardResponse(status), ct).ConfigureAwait(false);
        return status;
    }
}

internal sealed class GameRenameCharacterCommandHandler(IOnlineUserQueryDomainService users,
    ICharacterRenameDomainService rename, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<GameRenameCharacterCommand, CharacterRenameStatus>
{
    public async ValueTask<CharacterRenameStatus> HandleAsync(
        CommandExecutionContext context, GameRenameCharacterCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection.ConnectionId;
        var status = CharacterRenameStatus.Unavailable;
        if (users.TryGetByConnection(connection, out var user) && user?.AccountId is { } account
            && command.Request is { OldName: { } oldName, NewName: { } newName })
        {
            status = await units.WriteAsync(context, new("rename-character", []),
                (_, token) => rename.RenameAsync(account, command.Request.RosterPosition, oldName, newName, token), ct)
                .ConfigureAwait(false);
        }
        await outbox.RegisterCmdAsync(connection, new RenameCharacterResponse(status), ct).ConfigureAwait(false);
        return status;
    }
}

internal static class CharacterRenameRegistration
{
    internal static void AddCharacterRenameSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<ActivateCharacterRenameCardDecoder>(ClientMessageType.GameActivateCharacterRenameCard);
        services.AddGameCmdMessageEncoder<ActivateCharacterRenameCardResponse, ActivateCharacterRenameCardEncoder>();
        services.AddProtocolCommandHandler<GameActivateCharacterRenameCardCommand, CharacterRenameCardStatus, GameActivateCharacterRenameCardCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameActivateCharacterRenameCard, typeof(ActivateCharacterRenameCardRequest)));
        services.RegisterProtocolMessageHandler<ActivateCharacterRenameCardHandler, ActivateCharacterRenameCardRequest, GameActivateCharacterRenameCardCommand>(
            ClientMessageType.GameActivateCharacterRenameCard);

        services.AddGameCmdMessageDecoder<RenameCharacterDecoder>(ClientMessageType.GameRenameCharacter);
        services.AddGameCmdMessageEncoder<RenameCharacterResponse, RenameCharacterEncoder>();
        services.AddProtocolCommandHandler<GameRenameCharacterCommand, CharacterRenameStatus, GameRenameCharacterCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameRenameCharacter, typeof(RenameCharacterRequest)));
        services.RegisterProtocolMessageHandler<RenameCharacterHandler, RenameCharacterRequest, GameRenameCharacterCommand>(
            ClientMessageType.GameRenameCharacter);
    }
}
