using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.CharacterMood;

internal sealed record CharacterMoodRequest(GameMessageMetadata Metadata, ushort Mood) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameChangeCharacterMood;
}

internal sealed class CharacterMoodDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != sizeof(ushort))
            throw new InvalidDataException("CHANGE_EMOTION requires one u16 mood ID.");
        return new CharacterMoodRequest(metadata, BinaryPrimitives.ReadUInt16LittleEndian(body));
    }
}

internal sealed record CharacterMoodResponse(ushort Mood, CharacterMoodChange Result) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameChangeCharacterMood;
}

internal sealed class CharacterMoodEncoder : GameCmdMessageEncoder<CharacterMoodResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CharacterMoodResponse message)
    {
        if (message.Result != CharacterMoodChange.Applied)
            return OnePayload(message, new byte[] { 0, message.Result == CharacterMoodChange.Undefined ? (byte)1 : (byte)3 });

        var body = new byte[3];
        body[0] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(1), message.Mood);
        return OnePayload(message, body);
    }
}

internal sealed class CharacterMoodHandler(ICommandBus commands)
    : ClientMessageHandler<CharacterMoodRequest>, IProtocolCommandMessageHandler<GameChangeCharacterMoodCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, CharacterMoodRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameChangeCharacterMoodCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed record GameChangeCharacterMoodCommand(NetworkDispatchContext Dispatch, CharacterMoodRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameChangeCharacterMoodCommandHandler(ISelectedSessionDomainService sessions,
    ICharacterMoodDomainService moods, ICharacterVisibleSessionDomainService visibility, ICommandWorkUnits units,
    IGameCommandOutbox outbox, ICommandProjections projections)
    : ICommandHandler<GameChangeCharacterMoodCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameChangeCharacterMoodCommand command, CancellationToken ct)
    {
        var message = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(message.Metadata)
            || !sessions.TryGetInWorld(connection.ConnectionId, out var actor))
            return false;

        var result = await units.WriteAsync(execution, new("ChangeCharacterMood", [new(actor, connection, message.Metadata)]),
            (_, token) => moods.SetAsync(actor, message.Mood, token), ct).ConfigureAwait(false);
        if (!sessions.IsInWorld(actor))
            return false;

        await outbox.RegisterCmdAsync(connection.ConnectionId, new CharacterMoodResponse(message.Mood, result), ct).ConfigureAwait(false);
        if (result != CharacterMoodChange.Applied)
            return false;

        await projections.ProjectAsync(new NotificationAudience.TheseSessions(visibility.Resolve(actor)),
            new CharacterUserStateRefresh(actor, PublicOnly: true), ct).ConfigureAwait(false);
        return true;
    }
}

internal static class CharacterMoodRegistration
{
    internal static IServiceCollection AddCharacterMoodSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<CharacterMoodDecoder>(ClientMessageType.GameChangeCharacterMood);
        services.AddGameCmdMessageEncoder<CharacterMoodResponse, CharacterMoodEncoder>();
        services.AddProtocolCommandHandler<GameChangeCharacterMoodCommand, bool, GameChangeCharacterMoodCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameChangeCharacterMood, typeof(CharacterMoodRequest)));
        services.RegisterProtocolMessageHandler<CharacterMoodHandler, CharacterMoodRequest, GameChangeCharacterMoodCommand>(
            ClientMessageType.GameChangeCharacterMood);
        return services;
    }
}
