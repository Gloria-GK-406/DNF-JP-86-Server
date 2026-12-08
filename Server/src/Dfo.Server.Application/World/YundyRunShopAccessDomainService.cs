using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class YundyRunShopAccessDomainService(ITownAreaDomainService townAreas,
    IEventManagementDomainService events, YundyRunTownRuleService rules)
{
    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now,
        CancellationToken ct)
    {
        if (!rules.OwnsShop(npcId))
            return true;
        if (townAreas.Find(session.CharacterId) is not { Area: var area, Session: var owner } || owner != session)
            return false;

        var eventOpen = await events.IsOpenAsync<YundyRunEvent>(now, ct).ConfigureAwait(false);
        return await rules.CanAccessShopAsync(area, eventOpen, ct).ConfigureAwait(false);
    }
}
