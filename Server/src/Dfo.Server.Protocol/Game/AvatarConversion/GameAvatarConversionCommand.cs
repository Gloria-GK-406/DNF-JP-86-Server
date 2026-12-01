using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.AvatarConversion;

public sealed record GameAvatarConversionCommand(NetworkDispatchContext Dispatch, AvatarConversionRequest Input)
    : IProtocolCommand<AvatarConversionResult>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class GameAvatarConversionCommandHandler(ISelectedSessionDomainService sessions,
    IAvatarConversionDomainService service, ICommandWorkUnits units, ICommandProjections projections,
    IGameCommandOutbox outbox, ILogger<GameAvatarConversionCommandHandler> logger)
    : ICommandHandler<GameAvatarConversionCommand, AvatarConversionResult>
{
    public async ValueTask<AvatarConversionResult> HandleAsync(CommandExecutionContext context,
        GameAvatarConversionCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection.ConnectionId;
        if (context.Request is not CommandRequestContext.ProtocolEffectSelected selected
            || sessions.FindByConnection(connection) is not { } session || selected.Recipient.Session != session)
            return await Reject(AvatarConversionRejection.NoSession).ConfigureAwait(false);
        if (command.Input.Input is not { } input)
            return await Reject(AvatarConversionRejection.InvalidRequest).ConfigureAwait(false);

        var outcome = await units.WriteResultAsync(context,
            new("avatar-conversion", [selected.Recipient], CommandWorkUnitKind.MainSettlement), async (unit, token) =>
            {
                try
                {
                    return await service.ConvertAsync(session, input, unit.Footprint, token).ConfigureAwait(false);
                }
                catch (Exception failure) when (failure is not OperationCanceledException
                    && !TransactionOutcomeUncertainException.Contains(failure))
                {
                    unit.RequireRollback(failure);
                    logger.LogError(failure, "Avatar conversion failed for character {Character}", session.CharacterId);
                    return new AvatarConversionResult(AvatarConversionRejection.StorageFailure);
                }
            }, ct).ConfigureAwait(false);

        if (outcome is CommandWriteResult<AvatarConversionResult>.CommitRolledBack rollback)
        {
            logger.LogError(rollback.Cause, "Avatar conversion rolled back for character {Character}", session.CharacterId);
            return await Reject(AvatarConversionRejection.StorageFailure).ConfigureAwait(false);
        }
        if (outcome is not CommandWriteResult<AvatarConversionResult>.Returned returned)
            throw new InvalidOperationException("Avatar conversion returned no settlement.");
        if (returned.Value.Receipt is not { } receipt)
            return await Reject(returned.Value.Rejection).ConfigureAwait(false);

        await projections.ProjectAsync(new NotificationAudience.TheseCharacters([session.CharacterId]),
            new AvatarConversionCompleted(receipt), ct).ConfigureAwait(false);
        logger.LogInformation("Avatar conversion character={Character} mode={Mode} materialCount={Count} output={Output} ability={Ability}",
            session.CharacterId, input.Mode, receipt.Consumed.Length, receipt.Output.ItemId, receipt.Output.Attribute);
        return returned.Value;

        async ValueTask<AvatarConversionResult> Reject(AvatarConversionRejection reason)
        {
            logger.LogInformation("Avatar conversion connection={Connection} rejected reason={Reason}", connection, reason);
            await outbox.RegisterCmdAsync(connection, new AvatarConversionResponse(null), ct).ConfigureAwait(false);
            return new(reason);
        }
    }
}
