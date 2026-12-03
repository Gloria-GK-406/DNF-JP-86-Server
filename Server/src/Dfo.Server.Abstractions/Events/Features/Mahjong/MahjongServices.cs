using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface IMahjongDefinitionSource
{
    ValueTask<MahjongDefinition> ReadAsync(CancellationToken cancellationToken);
}

public interface IMahjongPersistence
{
    ValueTask<MahjongDay> ReadAsync(AccountId account, string season, long day, CancellationToken cancellationToken);
    ValueTask SaveAsync(AccountId account, string season, long day, MahjongDay state, CancellationToken cancellationToken);
    ValueTask<bool> CreditRunAsync(AccountId account, string season, Guid run, CancellationToken cancellationToken);
}

public interface IMahjongDomainService
{
    ValueTask<TownNpcDisplay?> ReadNpcDisplayAsync(byte town, byte area, int? changedEventId, DateTimeOffset at,
        CancellationToken cancellationToken);
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset at,
        CancellationToken cancellationToken);
    ValueTask<MahjongAvailability?> AvailabilityAsync(SelectedSessionIdentity session, DateTimeOffset at, CancellationToken cancellationToken);
    ValueTask<MahjongMove> PlayAsync(SelectedSessionIdentity session, MahjongAction action, byte value, DateTimeOffset at,
        CancellationToken cancellationToken);
    ValueTask<bool> RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset at,
        CancellationToken cancellationToken);
}
