using Dfo.Server.Abstractions.Administration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.HttpOperations;

namespace Dfo.Server.Application.Administration;

public sealed record QueryGmWeeklyAttendanceSettingsCommand(string Secret) : HttpOperationCommand;

internal sealed class GmWeeklyAttendanceCommandHandler(IGmAccessDomainService access, IWeeklyAttendanceDomainService attendance,
    ICommandWorkUnits units) : ICommandHandler<QueryGmWeeklyAttendanceSettingsCommand, HttpRouteReply>
{
    public ValueTask<HttpRouteReply> HandleAsync(CommandExecutionContext context, QueryGmWeeklyAttendanceSettingsCommand command,
        CancellationToken token) => GmSettingsWork.Read(units, context, "query-gm-weekly-attendance-settings", async ct =>
        {
            await GmManagedEventAccess.AuthorizeAsync(access, command.Secret, ct);
            return await attendance.SettingsAsync(ct);
        }, token);
}
