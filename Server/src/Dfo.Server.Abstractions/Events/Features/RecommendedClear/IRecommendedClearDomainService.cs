using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Events;

public interface IRecommendedClearDomainService
{
    ValueTask RecordAsync(AccountId account, CharacterId character, DungeonRunState run,
        int level, DateTimeOffset settledAt, CancellationToken ct);
}
