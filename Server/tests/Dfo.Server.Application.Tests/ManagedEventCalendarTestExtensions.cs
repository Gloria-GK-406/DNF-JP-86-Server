using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Tests;

/// <summary>The calendar rows a player is sent, read through the same projection the client entry uses.</summary>
internal static class ManagedEventCalendarTestExtensions
{
    internal static async ValueTask<EventInfo[]> GetEventInfoListAsync(this IEventManagementDomainService events,
        AccountId account, DateTimeOffset now, CancellationToken ct) =>
        (await ((EventManagementDomainService)events).ReadPlayerContributionsAsync(account, now, ct).ConfigureAwait(false)).Information;
}
