using Dfo.Server.Application.Administration;
using Dfo.Server.Data.Administration;
using Dfo.Server.HttpApi;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Dfo.Server.GmWeb;

internal static class GmWeeklyAttendanceEndpoints
{
    internal static void Map(RouteGroupBuilder group) =>
        GmRouteMapping.Map(group, "GET", "/api/gm/v1/events/weekly-attendance/settings", HttpRouteOperation.WeeklyAttendance,
            (HttpContext context) => new QueryGmWeeklyAttendanceSettingsCommand(context.Request.Cookies[GmAccessBoundary.SessionCookie]!),
            new GmRequiredPermission(GmPermission.All));
}
