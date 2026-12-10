using Dfo.Server.Data.World;
using Dfo.Server.Data.Accounts;

namespace Dfo.Server.Abstractions.World;

public interface IEpicRoadDomainService
{
    const int DungeonId = 6004;
    const int EventId = 286;
    const int ShopNpcId = 1126;
    const int ShopId = 174;
    const byte TownId = 28;
    const byte GateArea = 0;

    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
}

public interface IEpicRoadAccessDomainService
{
    ValueTask<bool> IsOpenAsync(DateTimeOffset at, CancellationToken ct);
    ValueTask<byte?> RemainingAsync(AccountId owner, DateTimeOffset at, CancellationToken ct);
    ValueTask<bool> TryAddEntryAsync(AccountId owner, DateTimeOffset at, CancellationToken ct);
    ValueTask<bool> CanEnterTownAsync(SelectedSessionIdentity session, CancellationToken ct);
    ValueTask<bool> TrySpendEntryAsync(AccountId owner, DateTimeOffset at, CancellationToken ct);
}
