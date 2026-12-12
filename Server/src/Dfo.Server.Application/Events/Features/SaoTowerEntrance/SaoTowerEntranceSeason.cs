using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>The tower's progression belongs to this activity's season; a new season starts the tower from its first floor.</summary>
internal sealed class SaoTowerEntranceSeason(IEventManagementDomainService activities) : ISaoTowerSeasonSource
{
    public async ValueTask<string?> OpenSeasonAsync(DateTimeOffset at, CancellationToken ct)
    {
        if (!await activities.IsOpenAsync<SaoTowerEntranceEvent>(at, ct).ConfigureAwait(false)) return null;
        return (await activities.ListAsync(at, ct).ConfigureAwait(false)).Entries
            .Single(x => x.EventId == SaoTowerEntranceEvent.Definition.EventId).SeasonId;
    }
}
