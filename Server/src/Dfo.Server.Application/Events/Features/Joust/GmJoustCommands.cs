using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.HttpOperations;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Administration;

public sealed record QueryGmJoustSettingsCommand(string Secret) : HttpOperationCommand;
public sealed record QueryGmJoustCurrentRoundCommand(string Secret) : HttpOperationCommand;
public sealed record ChangeGmJoustSettingsCommand(string Secret, JoustSettingsChange Change) : HttpOperationCommand;
public sealed record ChangeGmJoustChampionCommand(string Secret, JoustChampionChange Change) : HttpOperationCommand;

internal sealed class GmJoustCommandHandler(IGmJoustDomainService joust, ICommandWorkUnits units)
    : ICommandHandler<QueryGmJoustSettingsCommand, HttpRouteReply>, ICommandHandler<QueryGmJoustCurrentRoundCommand, HttpRouteReply>,
      ICommandHandler<ChangeGmJoustSettingsCommand, HttpRouteReply>, ICommandHandler<ChangeGmJoustChampionCommand, HttpRouteReply>
{
    public ValueTask<HttpRouteReply> HandleAsync(CommandExecutionContext context, QueryGmJoustSettingsCommand command, CancellationToken token) =>
        GmSettingsWork.Read(units, context, "query-gm-joust-settings", t => joust.SettingsAsync(command.Secret, t), token);
    public ValueTask<HttpRouteReply> HandleAsync(CommandExecutionContext context, QueryGmJoustCurrentRoundCommand command, CancellationToken token) =>
        GmSettingsWork.Read(units, context, "query-gm-joust-current-round", t => joust.CurrentRoundAsync(command.Secret, t), token);
    public ValueTask<HttpRouteReply> HandleAsync(CommandExecutionContext context, ChangeGmJoustSettingsCommand command, CancellationToken token) =>
        GmSettingsWork.Write(units, context, "change-gm-joust-settings", t => joust.SaveAsync(command.Secret, command.Change, t), token);
    public ValueTask<HttpRouteReply> HandleAsync(CommandExecutionContext context, ChangeGmJoustChampionCommand command, CancellationToken token) =>
        GmSettingsWork.Write(units, context, "change-gm-joust-champion", t => joust.SetChampionAsync(command.Secret, command.Change, t), token);
}
