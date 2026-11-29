using System.Buffers.Binary;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.MonsterCardCompound;

internal sealed record MonsterCardCompoundRequest(GameMessageMetadata Metadata, MonsterCardCompoundInput? Input)
    : IEffectSettlementRequest
{
    public ClientMessageType MessageType => ClientMessageType.GameMonsterCardCompound;
    public ReplayProjectionNeeds MinimumReplayNeeds => ReplayProjectionNeeds.Inventory;
}

internal sealed class MonsterCardCompoundDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 6) return new MonsterCardCompoundRequest(metadata, null);
        try
        {
            return new MonsterCardCompoundRequest(metadata, new(FromMain(body), FromMain(body[2..]), FromMain(body[4..])));
        }
        catch (InventorySlotMappingException)
        {
            return new MonsterCardCompoundRequest(metadata, null);
        }
    }

    private static BusinessSlot FromMain(ReadOnlySpan<byte> body) =>
        A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, BinaryPrimitives.ReadUInt16LittleEndian(body)));
}

internal sealed record MonsterCardCompoundResponse(byte Error, MonsterCardCompoundInput? Input = null,
    MonsterCardCompoundReceipt? Receipt = null) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameMonsterCardCompound;
}

internal sealed class MonsterCardCompoundEncoder : GameCmdMessageEncoder<MonsterCardCompoundResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(MonsterCardCompoundResponse message)
    {
        if (message.Input is not { } input || message.Receipt is not { } receipt)
            return OnePayload(message, GameCmdEnvelope.Refuse(message.Error));

        // A21 023ABAD0 consumes three slots, a counted result list, then a result flag.
        var body = new byte[19];
        body[0] = 1;
        WriteMainSlot(body.AsSpan(1), input.Binder);
        WriteMainSlot(body.AsSpan(3), input.First);
        WriteMainSlot(body.AsSpan(5), input.Second);
        body[7] = 1;
        WriteMainSlot(body.AsSpan(8), receipt.Output);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(10), receipt.ItemId);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(14), 1);
        return OnePayload(message, body);
    }

    private static void WriteMainSlot(Span<byte> destination, BusinessSlot slot)
    {
        var wire = A21InventoryLayout.ToGameSlot(slot);
        if (wire.Space != InventoryContainerType.Main) throw new InvalidDataException("Card compound requires a main inventory slot.");
        BinaryPrimitives.WriteUInt16LittleEndian(destination, checked((ushort)wire.Index));
    }
}

internal sealed record GameMonsterCardCompoundCommand(NetworkDispatchContext Dispatch, MonsterCardCompoundRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameMonsterCardCompoundCommandHandler(ISelectedSessionDomainService sessions,
    IMonsterCardCompoundDomainService cards, ICommandWorkUnits units, IGameCommandOutbox outbox,
    ILogger<GameMonsterCardCompoundCommandHandler> logger)
    : ICommandHandler<GameMonsterCardCompoundCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameMonsterCardCompoundCommand command,
        CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (command.Input.Input is not { } input || context.Request is not CommandRequestContext.ProtocolEffectSelected selected
            || !sessions.IsInWorld(selected.Recipient.Session))
            return await RefuseAsync().ConfigureAwait(false);

        var outcome = await units.WriteResultAsync(context,
            new("monster-card-compound", [selected.Recipient], CommandWorkUnitKind.MainSettlement),
            async (unit, token) =>
            {
                try
                {
                    return new Settlement(await cards.CompoundAsync(selected.Recipient.Session, input, unit.Footprint, token)
                        .ConfigureAwait(false), null);
                }
                catch (Exception failure) when (failure is not OperationCanceledException
                    && !TransactionOutcomeUncertainException.Contains(failure))
                {
                    unit.RequireRollback(failure);
                    return new Settlement(default, failure);
                }
            }, ct).ConfigureAwait(false);
        var settlement = outcome switch
        {
            CommandWriteResult<Settlement>.Returned returned => returned.Value,
            CommandWriteResult<Settlement>.CommitRolledBack rollback => new Settlement(default, rollback.Cause),
            _ => throw new InvalidOperationException("Card compound returned no transaction result."),
        };
        if (settlement.Failure is ContainerAdditionException { Reason: ContainerAdditionFailure.NoRoom })
            return await RefuseAsync(0x04).ConfigureAwait(false);
        if (settlement.Failure is { } failure)
            logger.LogError(failure, "Monster card compound failed for {Character}", selected.Recipient.Session.CharacterId);
        if (settlement.Result.Receipt is not { } receipt)
            return await RefuseAsync(settlement.Result.Rejection == MonsterCardCompoundRejection.DifferentRarity
                ? (byte)0x11 : (byte)0x13).ConfigureAwait(false);

        var updates = new List<InventoryItemState>();
        var emptied = new List<GameSlot>();
        foreach (var change in receipt.Changes)
        {
            var wire = A21InventoryLayout.ToGameSlot(change.Slot);
            if (change.Core is { } item)
                updates.Add(new(item.ItemUid, wire.Index, item.ToCore()));
            else
                emptied.Add(wire);
        }

        // The native ACK applies relative changes and launches the result window first.
        // Follow with absolute slot state, including merged counts and slots that became empty.
        await outbox.RegisterBatchAsync(connection,
            [new MonsterCardCompoundResponse(0, input, receipt), .. GameInventoryDelivery.Notifications(
                [new(InventoryContainerType.Main, updates, receipt.PreparedAt)], [], emptied, receipt.PreparedAt)], ct)
            .ConfigureAwait(false);
        return true;

        async ValueTask<bool> RefuseAsync(byte error = 0x13)
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId, new MonsterCardCompoundResponse(error), ct).ConfigureAwait(false);
            return false;
        }
    }

    private sealed record Settlement(MonsterCardCompoundResult Result, Exception? Failure);
}

internal sealed class MonsterCardCompoundHandler(ICommandBus commands)
    : ClientMessageHandler<MonsterCardCompoundRequest>, IProtocolCommandMessageHandler<GameMonsterCardCompoundCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, MonsterCardCompoundRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameMonsterCardCompoundCommand(context, message), ct).ConfigureAwait(false);
}

internal static class MonsterCardCompoundRegistration
{
    internal static void AddMonsterCardCompoundSlice(this IServiceCollection services)
    {
        const ClientMessageType type = ClientMessageType.GameMonsterCardCompound;
        services.AddGameCmdMessageDecoder<MonsterCardCompoundDecoder>(ClientMessageType.GameMonsterCardCompound);
        services.AddGameCmdMessageEncoder<MonsterCardCompoundResponse, MonsterCardCompoundEncoder>();
        services.AddProtocolCommandHandler<GameMonsterCardCompoundCommand, bool, GameMonsterCardCompoundCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch], new ProtocolCommandMessageBinding(type, typeof(MonsterCardCompoundRequest)));
        services.RegisterProtocolMessageHandler<MonsterCardCompoundHandler, MonsterCardCompoundRequest, GameMonsterCardCompoundCommand>(type);
    }
}
