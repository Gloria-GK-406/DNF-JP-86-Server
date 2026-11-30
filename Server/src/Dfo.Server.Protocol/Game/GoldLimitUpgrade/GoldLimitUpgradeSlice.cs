using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.GoldLimitUpgrade;

internal sealed record GoldLimitUpgradeRequest(GameMessageMetadata Metadata, byte? TargetTier) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameGoldLimitUpgrade;
}

internal sealed class GoldLimitUpgradeDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new GoldLimitUpgradeRequest(metadata, body.Length == 15 ? body[14] : null);
}

internal sealed record GoldLimitUpgradeReply(byte Tier, uint DetailCode = 0) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameGoldLimitUpgrade;
}

internal sealed class GoldLimitUpgradeReplyEncoder : GameCmdMessageEncoder<GoldLimitUpgradeReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(GoldLimitUpgradeReply message)
    {
        if (message.DetailCode == 0)
            return OnePayload(message, new byte[] { 1, message.Tier, 0, 0, 0, 0 });

        // On failure the dispatcher consumes two bytes before the handler reads its five.
        var body = new byte[7];
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(3), message.DetailCode);
        return OnePayload(message, body);
    }
}

internal sealed record GoldLimitStateMessage(byte Tier) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x039B;
    internal override byte[] EncodeBody() => [Tier];
}

internal sealed record GameGoldLimitUpgradeCommand(NetworkDispatchContext Dispatch, GoldLimitUpgradeRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GoldLimitUpgradeHandler(ICommandBus commands)
    : ClientMessageHandler<GoldLimitUpgradeRequest>, IProtocolCommandMessageHandler<GameGoldLimitUpgradeCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, GoldLimitUpgradeRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameGoldLimitUpgradeCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GameGoldLimitUpgradeCommandHandler(
    ISelectedSessionDomainService sessions, ICharacterGoldLimitUpgradeDomainService upgrades, ICommandWorkUnits units,
    IGameCommandOutbox outbox, TimeProvider time, ILogger<GameGoldLimitUpgradeCommandHandler> logger)
    : ICommandHandler<GameGoldLimitUpgradeCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameGoldLimitUpgradeCommand command,
        CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var input = command.Input;
        if (input.TargetTier is not { } tier || GameRequestFreshness.IsStale(input.Metadata)
            || !sessions.TryGetInWorld(connection.ConnectionId, out var actor))
            return await RejectAsync(GoldLimitUpgradeStatus.NotAllowed).ConfigureAwait(false);

        var recipient = new SelectedSessionRecipient(actor, connection, input.Metadata);
        var outcome = await units.WriteResultAsync(context, new("gold-limit-upgrade", [recipient]), async (unit, token) =>
        {
            try
            {
                return await upgrades.UpgradeAsync(actor.CharacterId, tier, token).ConfigureAwait(false);
            }
            catch (Exception failure) when (failure is not OperationCanceledException
                && !TransactionOutcomeUncertainException.Contains(failure))
            {
                unit.RequireRollback(failure);
                logger.LogWarning(failure, "Gold limit upgrade rolled back for character {Character}", actor.CharacterId.Value);
                return new GoldLimitUpgradeResult(GoldLimitUpgradeStatus.NotAllowed);
            }
        }, ct).ConfigureAwait(false);

        if (outcome is CommandWriteResult<GoldLimitUpgradeResult>.CommitRolledBack rollback)
        {
            logger.LogWarning(rollback.Cause, "Gold limit upgrade commit rolled back for character {Character}", actor.CharacterId.Value);
            return await RejectAsync(GoldLimitUpgradeStatus.NotAllowed).ConfigureAwait(false);
        }
        var result = ((CommandWriteResult<GoldLimitUpgradeResult>.Returned)outcome).Value;
        if (result.Status != GoldLimitUpgradeStatus.Upgraded)
            return await RejectAsync(result.Status).ConfigureAwait(false);

        await outbox.RegisterBatchAsync(connection,
            [new GoldLimitUpgradeReply(result.Tier), new GoldLimitStateMessage(result.Tier),
                GameInventoryDelivery.CarriedGoldNotification(result.GoldAfter, time.GetUtcNow())], ct).ConfigureAwait(false);
        return true;

        async ValueTask<bool> RejectAsync(GoldLimitUpgradeStatus status)
        {
            // The client has a dedicated insufficient-gold branch and a generic failure branch.
            var detail = status == GoldLimitUpgradeStatus.InsufficientGold ? 1u : 2u;
            await outbox.RegisterCmdAsync(connection.ConnectionId, new GoldLimitUpgradeReply(0, detail), ct).ConfigureAwait(false);
            return false;
        }
    }
}

internal static class GoldLimitUpgradeRegistration
{
    internal static void AddGoldLimitUpgradeSlice(this IServiceCollection services)
    {
        const ClientMessageType type = ClientMessageType.GameGoldLimitUpgrade;
        services.AddProtocolCommandHandler<GameGoldLimitUpgradeCommand, bool, GameGoldLimitUpgradeCommandHandler>(
            new ProtocolCommandMessageBinding(type, typeof(GoldLimitUpgradeRequest)));
        services.AddGameCmdMessageDecoder<GoldLimitUpgradeDecoder>(type);
        services.RegisterProtocolMessageHandler<GoldLimitUpgradeHandler, GoldLimitUpgradeRequest, GameGoldLimitUpgradeCommand>(type);
        services.AddGameCmdMessageEncoder<GoldLimitUpgradeReply, GoldLimitUpgradeReplyEncoder>();
        services.AddGameNotiMessageEncoder<GoldLimitStateMessage, GameNotiStateSynchronizationEncoder<GoldLimitStateMessage>>();
    }
}
