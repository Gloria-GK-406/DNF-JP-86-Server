using System.Buffers.Binary;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.CranePickup;

internal sealed record CranePickupRequest(GameMessageMetadata Metadata, ushort Index, uint ItemId) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameCranePickup;
}

internal sealed record CranePickupResponse(CranePickupResult? Prize) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameCranePickup;
}

internal sealed class CranePickupDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) => body.Length == 6
        ? new CranePickupRequest(metadata, BinaryPrimitives.ReadUInt16LittleEndian(body), BinaryPrimitives.ReadUInt32LittleEndian(body[2..]))
        : throw new InvalidDataException("Crane pickup requires a prize index and item ID.");
}

internal sealed class CranePickupEncoder : GameCmdMessageEncoder<CranePickupResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CranePickupResponse message) =>
        OnePayload(message, Encode(message));

    internal static byte[] Encode(CranePickupResponse message)
    {
        if (message.Prize is not { } prize) return GameCmdEnvelope.Refuse(4);
        Span<byte> payload = stackalloc byte[6];
        BinaryPrimitives.WriteInt32LittleEndian(payload, prize.ItemId);
        BinaryPrimitives.WriteInt16LittleEndian(payload[4..], prize.Count);
        return GameCmdEnvelope.Accept(payload);
    }
}

internal sealed record GameCranePickupCommand(NetworkDispatchContext Dispatch, CranePickupRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class CranePickupHandler(ICommandBus commands) : ClientMessageHandler<CranePickupRequest>,
    IProtocolCommandMessageHandler<GameCranePickupCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, CranePickupRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameCranePickupCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GameCranePickupCommandHandler(ISelectedSessionDomainService sessions, ICraneMinigameDomainService crane,
    ICommandWorkUnits units, IGameCommandOutbox outbox) : ICommandHandler<GameCranePickupCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameCranePickupCommand command, CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(input.Metadata) || !sessions.TryGetInWorld(connection.ConnectionId, out var session))
            return false;

        var recipient = new SelectedSessionRecipient(session, connection, input.Metadata);
        var attempt = await units.WriteAsync(context, new("crane.pickup", [recipient]),
            (_, token) => crane.PickupAsync(session, input.Index, input.ItemId, token), ct).ConfigureAwait(false);
        // Even a failure ACK advances the A21 window, so stale pickups must not finish its new animation.
        if (attempt.Superseded) return false;
        await outbox.RegisterSessionCmdAsync(session, new CranePickupResponse(attempt.Prize), ct).ConfigureAwait(false);
        return attempt.Prize is not null;
    }
}

internal static class CranePickupRegistration
{
    internal static IServiceCollection AddCranePickupSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<CranePickupDecoder>(ClientMessageType.GameCranePickup);
        services.AddGameCmdMessageEncoder<CranePickupResponse, CranePickupEncoder>();
        services.AddProtocolCommandHandler<GameCranePickupCommand, bool, GameCranePickupCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameCranePickup, typeof(CranePickupRequest)));
        services.RegisterProtocolMessageHandler<CranePickupHandler, CranePickupRequest, GameCranePickupCommand>(ClientMessageType.GameCranePickup);
        return services;
    }
}
