using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.AvatarDisjoint;

public sealed record GameAvatarDisjointCommand(NetworkDispatchContext Dispatch, AvatarDisjointRequest Input)
    : IProtocolCommand<AvatarDisjointResult>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class GameAvatarDisjointCommandHandler(IAvatarDisjointDomainService avatars, ICommandWorkUnits units,
    ICommandProjections projections, IGameCommandOutbox outbox, ILogger<GameAvatarDisjointCommandHandler> logger)
    : ICommandHandler<GameAvatarDisjointCommand, AvatarDisjointResult>
{
    public async ValueTask<AvatarDisjointResult> HandleAsync(CommandExecutionContext context, GameAvatarDisjointCommand command,
        CancellationToken ct)
    {
        var result = new AvatarDisjointResult(AvatarDisjointRejection.InvalidRequest);
        if (context.Request is CommandRequestContext.ProtocolEffectSelected selected
            && command.Input.Source is { } source && command.Input.ExpectedItemId > 0)
        {
            var session = selected.Recipient.Session;
            var unitResult = await units.WriteResultAsync(context,
                new("avatar-disjoint", [selected.Recipient], CommandWorkUnitKind.MainSettlement),
                async (unit, token) =>
                {
                    try
                    {
                        return await avatars.DisjointAsync(session, source, command.Input.ExpectedItemId, unit.Footprint, token)
                            .ConfigureAwait(false);
                    }
                    catch (Exception failure) when (failure is not OperationCanceledException
                        && !TransactionOutcomeUncertainException.Contains(failure))
                    {
                        unit.RequireRollback(failure);
                        if (failure is ContainerAdditionException { Reason: ContainerAdditionFailure.NoRoom })
                            return new AvatarDisjointResult(AvatarDisjointRejection.InventoryFull);
                        logger.LogError(failure, "Avatar disjoint failed character={Character}", session.CharacterId);
                        return new AvatarDisjointResult(AvatarDisjointRejection.CannotDisjoint);
                    }
                }, ct).ConfigureAwait(false);
            if (unitResult is CommandWriteResult<AvatarDisjointResult>.Returned returned)
                result = returned.Value;
            else if (unitResult is CommandWriteResult<AvatarDisjointResult>.CommitRolledBack rollback)
                logger.LogError(rollback.Cause, "Avatar disjoint rolled back character={Character}", session.CharacterId);
        }

        if (result.Receipt is { } receipt)
            await projections.ProjectAsync(new NotificationAudience.TheseCharacters([receipt.Session.CharacterId]),
                new AvatarDisjointCompleted(receipt), ct).ConfigureAwait(false);
        else
            await outbox.RegisterCmdAsync(command.Dispatch.Connection.ConnectionId,
                new AvatarDisjointResponse(null, result.Rejection == AvatarDisjointRejection.InventoryFull ? (byte)0x04 : (byte)0x13),
                ct).ConfigureAwait(false);
        return result;
    }
}
