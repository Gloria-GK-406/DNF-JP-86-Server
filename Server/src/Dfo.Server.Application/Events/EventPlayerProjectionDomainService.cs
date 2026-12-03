using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class EventPlayerProjectionDomainService(EventManagementDomainService events, TimeProvider clock) : IEventPlayerProjectionDomainService
{
    public async ValueTask<(DateTimeOffset At, EventPlayerSnapshot Snapshot)> ReadNowAsync(AccountId account, CancellationToken ct)
    {
        var at = clock.GetUtcNow();
        return (at, await ReadAtAsync(account, at, ct).ConfigureAwait(false));
    }

    public async ValueTask<EventPlayerSnapshot> ReadAtAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        var contributions = await events.ReadPlayerContributionsAsync(account, at, ct).ConfigureAwait(false);
        return new(contributions.Information)
        {
            ScheduledDungeons = contributions.Dungeons,
            ScheduledActivities = contributions.Activities,
            ScheduledQuests = contributions.Quests,
        };
    }
}
