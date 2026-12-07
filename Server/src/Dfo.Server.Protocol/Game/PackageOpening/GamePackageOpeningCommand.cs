using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using System.Buffers.Binary;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.OnlineUsers;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.GrowthEquipment;
using Microsoft.Extensions.Logging;

using Dfo.Server.Abstractions.Transactions;

namespace Dfo.Server.Protocol.Game.PackageOpening;

public sealed record GamePackageOpeningCommand(NetworkDispatchContext Dispatch, PackageOpeningRequest Input) : IProtocolCommand<PackageOpeningResult>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}
public sealed class GamePackageOpeningCommandHandler(ISelectedSessionDomainService sessions, IOnlineUserQueryDomainService onlineUsers,
    IPackageOpeningDomainService packages, IAvatarPackageOpeningDomainService avatars, TimeProvider clock, ICommandWorkUnits units, ICommandProjections projections,
    IGameCommandOutbox outbox, IGrowthEquipmentDomainService growthEquipment,
    ILogger<GamePackageOpeningCommandHandler> logger) : ICommandHandler<GamePackageOpeningCommand, PackageOpeningResult>
{
    public async ValueTask<PackageOpeningResult> HandleAsync(CommandExecutionContext context, GamePackageOpeningCommand command, CancellationToken ct)
    {
        var request = context.Request ?? throw new InvalidOperationException("Opening requires its explicit request.");
        var message = command.Input;
        var session = sessions.FindByConnection(command.Dispatch.Connection.ConnectionId);
        PackageOpeningResult result;
        if (message.Input is null) result = new(OpeningRejection.InvalidRequest);
        else if (session is null || request is CommandRequestContext.ProtocolEffectRejected
            || !onlineUsers.TryGetByConnection(command.Dispatch.Connection.ConnectionId, out var online) || online is null)
            result = new(OpeningRejection.NoSession);
        else
        {
            if (request is not CommandRequestContext.ProtocolEffectSelected selected || selected.Recipient.Session != session)
                throw new InvalidOperationException("Opening requires its originally selected actor.");
            var outcome = await units.WriteResultAsync(context, new("PackageOpening", [selected.Recipient], CommandWorkUnitKind.MainSettlement),
                async (unit, token) =>
                {
                    var footprint = unit.Footprint;
                    try { return new ActionOutcome(message.AvatarInput is { } options ? await avatars.OpenAsync(session, OpeningWireSlots.Business(options), clock.GetUtcNow(), footprint, token).ConfigureAwait(false) : await packages.OpenAsync(session, OpeningWireSlots.Business(message.Input), clock.GetUtcNow(), footprint, token).ConfigureAwait(false), null); }
                    catch (Exception failure) when (failure is not OperationCanceledException && !TransactionOutcomeUncertainException.Contains(failure))
                    {
                        unit.RequireRollback(failure);
                        return new ActionOutcome(null, failure);
                    }
                }, ct).ConfigureAwait(false);
            result = outcome switch
            {
                CommandWriteResult<ActionOutcome>.Returned { Value: { Failure: { } failure } } => Refused(failure, command.Dispatch),
                CommandWriteResult<ActionOutcome>.Returned { Value: { Result: { } value } } => value,
                CommandWriteResult<ActionOutcome>.CommitRolledBack rollback => Refused(rollback.Cause, command.Dispatch),
                _ => throw new InvalidOperationException("Opening returned no action outcome."),
            };
        }
        logger.LogInformation("PackageOpening connection={ConnectionId} slot={Slot} result={Result} detail={Detail}",
            command.Dispatch.Connection.ConnectionId, message.Input?.SourceSlot, result.Rejection, result.Detail);
        var response = new PackageOpeningResponse(message.Input?.SourceSlot ?? 0, result);
        if (result.Receipt is { } receipt)
        {
            await projections.ProjectAsync(new NotificationAudience.TheseCharacters([receipt.Session.CharacterId]),
                new OpeningCompleted(receipt, [response]), ct).ConfigureAwait(false);
            if (result.GrowthWeaponRegistered && sessions.IsInWorld(receipt.Session))
            {
                var state = await growthEquipment.StateAsync(receipt.Session, clock.GetUtcNow(), ct).ConfigureAwait(false);
                await outbox.RegisterExplicitAsync(command.Dispatch.Connection.ConnectionId,
                    new([new GrowthEquipmentStateMessage(state)], []), ct).ConfigureAwait(false);
            }
        }
        else await outbox.RegisterCmdAsync(command.Dispatch.Connection.ConnectionId, response, ct).ConfigureAwait(false);
        return result;
    }
    private PackageOpeningResult Refused(Exception failure, NetworkDispatchContext dispatch)
    {
        if (failure is OpeningRejectedException rejected) return new(rejected.Reason, Detail: rejected.Message);
        logger.LogError(failure, "Package opening storage failure for {ConnectionId}", dispatch.Connection.ConnectionId);
        return new(OpeningRejection.StorageFailure);
    }
    private sealed record ActionOutcome(PackageOpeningResult? Result, Exception? Failure);
}
