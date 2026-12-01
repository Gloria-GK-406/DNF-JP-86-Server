using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.QuestProgress;

public sealed record DailyChallengeRewardRequest(GameMessageMetadata Metadata, uint GroupIndex) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameDailyChallengeReward;
}

internal sealed class DailyChallengeRewardDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) => body.Length == sizeof(uint)
        ? new DailyChallengeRewardRequest(metadata, BinaryPrimitives.ReadUInt32LittleEndian(body))
        : throw new InvalidDataException("Daily challenge reward requires one u32 group index.");
}

internal sealed record DailyChallengeRewardAcknowledgement(uint GroupIndex, bool Succeeded) : GameStateSynchronizationMessage, IGameCmdMessage
{
    internal override ushort Type => 0x02BC;

    internal override byte[] EncodeBody()
    {
        if (!Succeeded) return GameCmdEnvelope.Refuse(0);
        Span<byte> payload = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(payload, GroupIndex);
        BinaryPrimitives.WriteUInt32LittleEndian(payload[4..], 0);
        return GameCmdEnvelope.Accept(payload);
    }
}

public sealed record GameDailyChallengeRewardCommand(NetworkDispatchContext Dispatch, DailyChallengeRewardRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class DailyChallengeRewardHandler(ICommandBus commands) : ClientMessageHandler<DailyChallengeRewardRequest>,
    IProtocolCommandMessageHandler<GameDailyChallengeRewardCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, DailyChallengeRewardRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameDailyChallengeRewardCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GameDailyChallengeRewardCommandHandler(ISelectedSessionDomainService sessions,
    IDailyChallengeDomainService challenges, ICharacterEntryStateDomainService entries,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<GameDailyChallengeRewardCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameDailyChallengeRewardCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var session = sessions.FindByConnection(connection.ConnectionId);
        if (session is null || !sessions.IsInWorld(session)) return false;
        var recipient = new SelectedSessionRecipient(session, connection, command.Input.Metadata);
        var at = clock.GetUtcNow();
        var group = command.Input.GroupIndex;
        var settlement = await units.WriteAsync(execution, new("daily-challenge.claim-group", [recipient]),
            async (unit, token) =>
            {
                try
                {
                    return new GroupSettlement(await challenges.ClaimGroupAsync(session.AccountId, session.CharacterId, group, at, token).ConfigureAwait(false));
                }
                catch (ContainerAdditionException error) when (!TransactionOutcomeUncertainException.Contains(error))
                {
                    unit.RequireRollback(error);
                    return new GroupSettlement(null);
                }
            }, ct).ConfigureAwait(false);
        if (!sessions.IsInWorld(session)) return false;
        var receipt = settlement.Delivery;
        var frames = new List<IGameServerMessage> { new DailyChallengeRewardAcknowledgement(group, receipt is not null) };
        if (receipt is not null)
        {
            var current = await entries.LoadAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false);
            frames.AddRange(ItemGrantWireProjection.InventoryFrames(receipt, at));
            frames.Add(new DailyChallengeStateMessage(current.Progression));
        }
        await outbox.RegisterExplicitAsync(connection.ConnectionId, new(frames, []), ct).ConfigureAwait(false);
        return receipt is not null;
    }

    private sealed record GroupSettlement(ItemDeliveryReceipt? Delivery);
}
