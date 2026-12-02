using System.Buffers.Binary;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.MonsterDeath;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.GrowthCapsule;

public sealed record GrowthCapsuleRequest(GameMessageMetadata Metadata, bool EmptyBody) : IEffectSettlementRequest
{
    public ClientMessageType MessageType => ClientMessageType.GameGrowthCapsuleClaim;
    public ReplayProjectionNeeds MinimumReplayNeeds => ReplayProjectionNeeds.Experience | ReplayProjectionNeeds.Inventory;
}

internal sealed class GrowthCapsuleDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new GrowthCapsuleRequest(metadata, body.IsEmpty);
}

internal sealed record GrowthCapsuleResponse(GrowthCapsuleClaimResult Result) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameGrowthCapsuleClaim;
}

internal sealed class GrowthCapsuleEncoder : GameCmdMessageEncoder<GrowthCapsuleResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(GrowthCapsuleResponse message)
    {
        if (message.Result.Reward is not { } reward)
        {
            var reason = message.Result.Failure switch
            {
                GrowthCapsuleClaimFailure.NotInTown => (byte)0x13,
                GrowthCapsuleClaimFailure.InsufficientExperience => (byte)0x16,
                _ => (byte)0,
            };
            return OnePayload(message, GameCmdEnvelope.Refuse(reason));
        }

        var payload = new byte[13];
        BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(5), reward.ItemId);
        BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(9), reward.Count);
        return OnePayload(message, GameCmdEnvelope.Accept(payload));
    }
}

public sealed record GameGrowthCapsuleCommand(NetworkDispatchContext Dispatch, GrowthCapsuleRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class GameGrowthCapsuleCommandHandler(ISelectedSessionDomainService sessions,
    IGrowthCapsuleClaimDomainService claims, IExperienceCapsuleDomainService capsules, ICharacterDomainService characters,
    IAccountHonorDomainService honor, ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock,
    ILogger<GameGrowthCapsuleCommandHandler> logger) : ICommandHandler<GameGrowthCapsuleCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameGrowthCapsuleCommand command,
        CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (execution.Request is not CommandRequestContext.ProtocolEffectSelected selected
            || !sessions.IsInWorld(selected.Recipient.Session))
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId,
                new GrowthCapsuleResponse(new(null, GrowthCapsuleClaimFailure.NotInTown)), ct).ConfigureAwait(false);
            return false;
        }

        var session = selected.Recipient.Session;
        var result = new GrowthCapsuleClaimResult(null, GrowthCapsuleClaimFailure.Unavailable);
        if (command.Input.EmptyBody)
        {
            var settled = await units.WriteResultAsync<GrowthCapsuleClaimResult>(execution, new("GrowthCapsuleClaim", [selected.Recipient],
                CommandWorkUnitKind.MainSettlement), async (unit, token) =>
                {
                    try { return await claims.ClaimAsync(session, token).ConfigureAwait(false); }
                    catch (ContainerAdditionException error) when (error.Reason == ContainerAdditionFailure.NoRoom)
                    {
                        unit.RequireRollback(error);
                        return new(null, GrowthCapsuleClaimFailure.Unavailable);
                    }
                }, ct).ConfigureAwait(false);
            if (settled is CommandWriteResult<GrowthCapsuleClaimResult>.Returned returned)
                result = returned.Value;
            else if (settled is CommandWriteResult<GrowthCapsuleClaimResult>.CommitRolledBack rollback)
                logger.LogError(rollback.Cause, "Growth capsule claim rolled back for {CharacterId}", session.CharacterId);
        }

        var response = new GrowthCapsuleResponse(result);
        if (result.Failure == GrowthCapsuleClaimFailure.NotInTown)
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId, response, ct).ConfigureAwait(false);
            return false;
        }

        var frames = new List<IGameServerMessage> { response };
        frames.AddRange(ItemGrantWireProjection.InventoryFrames(result.Reward?.Delivery, clock.GetUtcNow()));
        var character = characters.Get(session.CharacterId);
        var progress = await character.ProgressAsync(ct).ConfigureAwait(false);
        var points = await character.RemainingSkillPointsAsync(ct).ConfigureAwait(false);
        if (progress is not null && points is not null)
        {
            var standing = await honor.ReadAsync(session.AccountId, ct).ConfigureAwait(false);
            var gauge = await capsules.ReadAsync(session.AccountId, progress.Level, ct).ConfigureAwait(false) ?? 0;
            frames.Add(new ExperienceNotification(progress.Level, progress.Experience, points, standing,
                ExperienceBonusLines.None, GrowthCapsuleExperience: gauge));
        }
        await outbox.RegisterBatchAsync(connection, frames, ct).ConfigureAwait(false);
        return result.Reward is not null;
    }
}

internal sealed class GrowthCapsuleHandler(ICommandBus commands) : ClientMessageHandler<GrowthCapsuleRequest>,
    IProtocolCommandMessageHandler<GameGrowthCapsuleCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, GrowthCapsuleRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameGrowthCapsuleCommand(context, message), ct).ConfigureAwait(false);
}

internal static class GrowthCapsuleRegistration
{
    public static void AddGrowthCapsuleSlice(this IServiceCollection services)
    {
        services.AddSessionEntryParticipant<GrowthCapsuleEntryParticipant>();
        services.AddGameCmdMessageDecoder<GrowthCapsuleDecoder>(ClientMessageType.GameGrowthCapsuleClaim);
        services.AddGameCmdMessageEncoder<GrowthCapsuleResponse, GrowthCapsuleEncoder>();
        services.AddProtocolCommandHandler<GameGrowthCapsuleCommand, bool, GameGrowthCapsuleCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch],
            new ProtocolCommandMessageBinding(ClientMessageType.GameGrowthCapsuleClaim, typeof(GrowthCapsuleRequest)));
        services.RegisterProtocolMessageHandler<GrowthCapsuleHandler, GrowthCapsuleRequest, GameGrowthCapsuleCommand>(
            ClientMessageType.GameGrowthCapsuleClaim);
    }
}
