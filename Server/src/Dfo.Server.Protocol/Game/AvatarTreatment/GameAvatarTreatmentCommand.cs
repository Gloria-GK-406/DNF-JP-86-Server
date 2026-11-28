using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.AvatarTreatment;

public sealed record GameAvatarTreatmentCommand(NetworkDispatchContext Dispatch, AvatarTreatmentRequest Input)
    : IProtocolCommand<AvatarTreatmentResult>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class GameAvatarTreatmentCommandHandler(ISelectedSessionDomainService sessions,
    IAvatarTreatmentDomainService avatars, ICommandWorkUnits units, ICommandProjections projections,
    IGameCommandOutbox outbox, ILogger<GameAvatarTreatmentCommandHandler> logger)
    : ICommandHandler<GameAvatarTreatmentCommand, AvatarTreatmentResult>
{
    public async ValueTask<AvatarTreatmentResult> HandleAsync(CommandExecutionContext context, GameAvatarTreatmentCommand command, CancellationToken ct)
    {
        var message = command.Input;
        var dye = message.MessageType == ClientMessageType.GameUseDye;
        var connection = command.Dispatch.Connection.ConnectionId;
        var session = sessions.FindByConnection(connection);
        if (!message.Valid || session is null || context.Request is CommandRequestContext.ProtocolEffectRejected
            || (dye ? message.Selection is not null : message.Selection is not { SourceItemId: > 0, TargetItemId: > 0 }))
            return await RejectAsync(AvatarTreatmentRejection.InvalidRequest).ConfigureAwait(false);
        if (context.Request is not CommandRequestContext.ProtocolEffectSelected selected || selected.Recipient.Session != session)
            throw new InvalidOperationException("Avatar treatment requires its originally selected actor.");

        AvatarTreatmentInput input;
        try
        {
            input = new(A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, message.SourceSlot)),
                A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Avatar, message.TargetSlot)), message.Selection);
        }
        catch (InventorySlotMappingException)
        {
            return await RejectAsync(AvatarTreatmentRejection.InvalidRequest).ConfigureAwait(false);
        }

        var outcome = await units.WriteResultAsync(context,
            new("avatar-treatment", [selected.Recipient], CommandWorkUnitKind.MainSettlement), async (unit, token) =>
            {
                try
                {
                    return await avatars.ApplyAsync(session, input, unit.Footprint, token).ConfigureAwait(false);
                }
                catch (Exception failure) when (failure is not OperationCanceledException
                    && !TransactionOutcomeUncertainException.Contains(failure))
                {
                    unit.RequireRollback(failure);
                    return new AvatarTreatmentResult(AvatarTreatmentRejection.StorageFailure);
                }
            }, ct).ConfigureAwait(false);
        var result = outcome switch
        {
            CommandWriteResult<AvatarTreatmentResult>.Returned returned => returned.Value,
            CommandWriteResult<AvatarTreatmentResult>.CommitRolledBack rollback => RolledBack(rollback.Cause),
            _ => throw new InvalidOperationException("Avatar treatment returned no settlement."),
        };
        if (result.Receipt is not { } receipt)
            return await RejectAsync(result.Rejection).ConfigureAwait(false);

        await projections.ProjectAsync(new NotificationAudience.TheseCharacters([session.CharacterId]),
            new AvatarTreatmentCompleted(receipt), ct).ConfigureAwait(false);
        return result;

        AvatarTreatmentResult RolledBack(Exception cause)
        {
            logger.LogError(cause, "Avatar treatment rolled back type={Type:X4} character={Character}",
                message.Metadata.Type, session.CharacterId);
            return new(AvatarTreatmentRejection.StorageFailure);
        }

        async ValueTask<AvatarTreatmentResult> RejectAsync(AvatarTreatmentRejection reason)
        {
            await outbox.RegisterCmdAsync(connection, new AvatarTreatmentResponse(dye), ct).ConfigureAwait(false);
            return new(reason);
        }
    }
}
