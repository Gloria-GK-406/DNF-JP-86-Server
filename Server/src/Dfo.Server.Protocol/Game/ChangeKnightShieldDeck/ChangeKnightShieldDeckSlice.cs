using System.Buffers.Binary;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.ChangeKnightShieldDeck;

internal sealed record ChangeKnightShieldDeckRequest(
    GameMessageMetadata Metadata, ImmutableArray<int> Slots) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameChangeKnightShieldDeck;
}

internal sealed class ChangeKnightShieldDeckDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != KnightShieldDeck.SlotCount * sizeof(int))
            return new ChangeKnightShieldDeckRequest(metadata, []);

        var slots = ImmutableArray.CreateBuilder<int>(KnightShieldDeck.SlotCount);
        for (var offset = 0; offset < body.Length; offset += sizeof(int))
            slots.Add(BinaryPrimitives.ReadInt32LittleEndian(body[offset..]));
        return new ChangeKnightShieldDeckRequest(metadata, slots.MoveToImmutable());
    }
}

internal sealed record ChangeKnightShieldDeckResponse(ImmutableArray<int> Slots) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameChangeKnightShieldDeck;
}

internal sealed class ChangeKnightShieldDeckEncoder : GameCmdMessageEncoder<ChangeKnightShieldDeckResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(ChangeKnightShieldDeckResponse message) =>
        OnePayload(message, message.Slots.IsEmpty
            ? new byte[] { 0, 2 }
            : [1, 0, .. StateSynchronizationPayloadCodec.EncodeKnightShieldDeck(message.Slots)]);
}

internal sealed class ChangeKnightShieldDeckHandler(ICommandBus commands)
    : ClientMessageHandler<ChangeKnightShieldDeckRequest>, IProtocolCommandMessageHandler<GameChangeKnightShieldDeckCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context,
        ChangeKnightShieldDeckRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameChangeKnightShieldDeckCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed record GameChangeKnightShieldDeckCommand(NetworkDispatchContext Dispatch,
    ChangeKnightShieldDeckRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameChangeKnightShieldDeckCommandHandler(ISelectedSessionDomainService sessions,
    IKnightShieldDeckDomainService decks, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<GameChangeKnightShieldDeckCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution,
        GameChangeKnightShieldDeckCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var input = command.Input;
        if (GameRequestFreshness.IsStale(input.Metadata)) return false;
        if (!sessions.TryGetInWorld(connection.ConnectionId, out var actor)) return false;

        var result = await units.WriteAsync(execution, new("ChangeKnightShieldDeck", [new(actor, connection, input.Metadata)]),
            (_, token) => decks.SaveAsync(actor, input.Slots, token), ct).ConfigureAwait(false);
        // The client reapplies all slots on the success branch. Reconcile a refused edit
        // by returning the unchanged deck in that same shape.
        await outbox.RegisterCmdAsync(connection.ConnectionId, new ChangeKnightShieldDeckResponse(result.Slots), ct)
            .ConfigureAwait(false);
        return result.Accepted;
    }
}

internal static class ChangeKnightShieldDeckRegistration
{
    internal static IServiceCollection AddChangeKnightShieldDeckSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<ChangeKnightShieldDeckDecoder>(ClientMessageType.GameChangeKnightShieldDeck);
        services.AddGameCmdMessageEncoder<ChangeKnightShieldDeckResponse, ChangeKnightShieldDeckEncoder>();
        services.AddProtocolCommandHandler<GameChangeKnightShieldDeckCommand, bool, GameChangeKnightShieldDeckCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameChangeKnightShieldDeck, typeof(ChangeKnightShieldDeckRequest)));
        services.RegisterProtocolMessageHandler<ChangeKnightShieldDeckHandler, ChangeKnightShieldDeckRequest,
            GameChangeKnightShieldDeckCommand>(ClientMessageType.GameChangeKnightShieldDeck);
        return services;
    }
}
