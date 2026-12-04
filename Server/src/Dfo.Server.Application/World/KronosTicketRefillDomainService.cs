using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal interface IKronosTicketRefillDomainService : IOnlineTicketRefillDomainService;

internal sealed class KronosTicketRefillDomainService(KronosDungeonRuleService rules, IEventManagementDomainService activity,
    ISelectedSessionDomainService sessions, ICharacterDomainService characters, IDailyRefillDomainService refill,
    IEventService events, TimeProvider clock) : IKronosTicketRefillDomainService
{
    public async ValueTask<bool> RefillOnlineTicketAsync(SelectedSessionIdentity session, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session)) return false;
        var at = clock.GetUtcNow();
        if (!await activity.IsOpenAsync<KronosEntranceEvent>(at, ct).ConfigureAwait(false)
            || !await rules.HasEntranceAsync(ct).ConfigureAwait(false))
            return false;
        var progress = await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
        if (progress is null || progress.Level < KronosDungeonRuleService.MinimumLevel) return false;

        var result = await refill.ApplyIndependentRefillAsync(session.AccountId, session.CharacterId,
            await rules.TicketRefillsAsync(ct).ConfigureAwait(false), at, ct).ConfigureAwait(false);
        if (result.Grants.Count > 0)
            await events.EnqueueAsync(new KronosTicketsRefilled(session.CharacterId,
                [.. result.Grants.Select(grant => grant.Slot).Distinct()]), ct).ConfigureAwait(false);
        return true;
    }
}
