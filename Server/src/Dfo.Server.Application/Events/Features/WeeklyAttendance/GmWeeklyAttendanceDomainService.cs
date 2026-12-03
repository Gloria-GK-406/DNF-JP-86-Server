using Dfo.Server.Abstractions.Administration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class GmWeeklyAttendanceDomainService(IGmAccessDomainService access, IWeeklyAttendanceDomainService attendance)
    : IGmWeeklyAttendanceDomainService
{
    public async ValueTask<WeeklyAttendanceSettings> SettingsAsync(string secret, CancellationToken ct)
    {
        await GmManagedEventAccess.AuthorizeAsync(access, secret, ct);
        return await attendance.SettingsAsync(ct);
    }
}
