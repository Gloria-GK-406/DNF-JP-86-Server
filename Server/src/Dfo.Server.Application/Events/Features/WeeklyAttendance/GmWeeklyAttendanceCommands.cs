using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.HttpOperations;

namespace Dfo.Server.Application.Administration;

public sealed record QueryGmWeeklyAttendanceSettingsCommand(string Secret) : HttpOperationCommand;

internal sealed class GmWeeklyAttendanceCommandHandler(IGmWeeklyAttendanceDomainService attendance, ICommandWorkUnits units)
    : ICommandHandler<QueryGmWeeklyAttendanceSettingsCommand, HttpRouteReply>
{
    public ValueTask<HttpRouteReply> HandleAsync(CommandExecutionContext context, QueryGmWeeklyAttendanceSettingsCommand command,
        CancellationToken token) =>
        GmSettingsWork.Read(units, context, "query-gm-weekly-attendance-settings", ct => attendance.SettingsAsync(command.Secret, ct), token);
}
