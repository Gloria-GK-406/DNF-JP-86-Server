using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.HttpOperations;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Administration;

public sealed record QueryGmEventsCommand(string Secret) : HttpOperationCommand;
public sealed record ChangeGmEventsCommand(string Secret, EventChange Change) : HttpOperationCommand;

internal sealed class GmEventsCommandHandler(IGmEventsDomainService events, ICommandWorkUnits units)
    : ICommandHandler<QueryGmEventsCommand, HttpRouteReply>, ICommandHandler<ChangeGmEventsCommand, HttpRouteReply>
{
    public ValueTask<HttpRouteReply> HandleAsync(CommandExecutionContext context, QueryGmEventsCommand command, CancellationToken token) =>
        GmSettingsWork.Read(units, context, "query-gm-events", t => events.ListAsync(command.Secret, t), token);
    public ValueTask<HttpRouteReply> HandleAsync(CommandExecutionContext context, ChangeGmEventsCommand command, CancellationToken token) =>
        GmSettingsWork.Write(units, context, "change-gm-events", t => events.ChangeAsync(command.Secret, command.Change, t), token);
}
