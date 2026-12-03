using Dfo.Server.Abstractions.Administration;
using Dfo.Server.Data.Administration;

namespace Dfo.Server.Application.Events;

internal static class GmManagedEventAccess
{
    internal static async ValueTask<GmIdentity> AuthorizeAsync(IGmAccessDomainService access, string secret, CancellationToken ct)
    {
        var actor = await access.IdentifyAsync(secret, ct)
            ?? throw new GmMailException(GmMailRefusal.Unauthorized, "会话已失效。");
        if (!actor.Permissions.HasFlag(GmPermission.All))
            throw new GmMailException(GmMailRefusal.Forbidden, "仅全权限管理员可管理活动。");
        return actor;
    }
}
