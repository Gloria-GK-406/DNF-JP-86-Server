using System.Buffers.Binary;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.CraneStart;

internal sealed record CraneStartRequest(GameMessageMetadata Metadata, ushort Slot) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameCraneStart;
}

internal sealed record CraneStartResponse(ushort Slot, CraneStartResult? Round) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameCraneStart;
}

internal sealed class CraneStartDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) => body.Length == 2
        ? new CraneStartRequest(metadata, BinaryPrimitives.ReadUInt16LittleEndian(body))
        : throw new InvalidDataException("Crane start requires one main inventory slot.");
}

internal sealed class CraneStartEncoder : GameCmdMessageEncoder<CraneStartResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CraneStartResponse message) =>
        OnePayload(message, Encode(message));

    internal static byte[] Encode(CraneStartResponse message)
    {
        if (message.Round is not { } round) return GameCmdEnvelope.Refuse(4);
        if (round.Board.Count != 6) throw new InvalidDataException("Crane start requires six prize indices.");
        Span<byte> payload = stackalloc byte[30];
        BinaryPrimitives.WriteUInt16LittleEndian(payload, message.Slot);
        BinaryPrimitives.WriteInt32LittleEndian(payload[2..], round.Debit.Remaining?.Value ?? 0);
        for (var i = 0; i < round.Board.Count; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(payload[(6 + i * 4)..], round.Board[i].Index);
        return GameCmdEnvelope.Accept(payload);
    }
}

internal sealed record GameCraneStartCommand(NetworkDispatchContext Dispatch, CraneStartRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class CraneStartHandler(ICommandBus commands) : ClientMessageHandler<CraneStartRequest>,
    IProtocolCommandMessageHandler<GameCraneStartCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, CraneStartRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameCraneStartCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GameCraneStartCommandHandler(ISelectedSessionDomainService sessions, ICraneMinigameDomainService crane,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock) : ICommandHandler<GameCraneStartCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameCraneStartCommand command, CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(input.Metadata) || !sessions.TryGetInWorld(connection.ConnectionId, out var session))
            return false;
        var wire = new GameSlot(InventoryContainerType.Main, input.Slot);
        BusinessSlot source;
        try { source = A21InventoryLayout.ToBusinessSlot(wire); }
        catch (InventorySlotMappingException)
        {
            await outbox.RegisterSessionCmdAsync(session, new CraneStartResponse(input.Slot, null), ct).ConfigureAwait(false);
            return false;
        }

        var recipient = new SelectedSessionRecipient(session, connection, input.Metadata);
        var response = await units.WriteAsync(context, new("crane.start", [recipient]),
            async (_, token) => new CraneStartResponse(input.Slot,
                await crane.StartAsync(session, source, token).ConfigureAwait(false)), ct).ConfigureAwait(false);
        if (response.Round is not { } result)
        {
            await outbox.RegisterSessionCmdAsync(session, response, ct).ConfigureAwait(false);
            return false;
        }

        var now = clock.GetUtcNow();
        var update = result.Debit.Remaining is { } remaining
            ? GameInventoryDelivery.Notification(new(wire.Space, [new InventoryItemState(null, wire.Index, remaining)], now))
            : GameInventoryDelivery.ClearedSlotNotification(wire.Space, wire.Index, now);
        await outbox.RegisterSessionExplicitAsync(session, new([response, update], []), ct).ConfigureAwait(false);
        return true;
    }
}

internal static class CraneStartRegistration
{
    internal static IServiceCollection AddCraneStartSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<CraneStartDecoder>(ClientMessageType.GameCraneStart);
        services.AddGameCmdMessageEncoder<CraneStartResponse, CraneStartEncoder>();
        services.AddProtocolCommandHandler<GameCraneStartCommand, bool, GameCraneStartCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameCraneStart, typeof(CraneStartRequest)));
        services.RegisterProtocolMessageHandler<CraneStartHandler, CraneStartRequest, GameCraneStartCommand>(ClientMessageType.GameCraneStart);
        return services;
    }
}
