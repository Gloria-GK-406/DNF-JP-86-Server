using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface IBeanstalkPersistence
{
    ValueTask<int> ReadStageAsync(string season, CharacterId character, CancellationToken ct);
    ValueTask SaveStageAsync(string season, CharacterId character, int stage, CancellationToken ct);
}

public interface IBeanstalkDomainService
{
    ValueTask<int?> ReadStageAsync(CharacterId character, DateTimeOffset at, CancellationToken ct);
    ValueTask<bool> CanUseNpcAsync(SelectedSessionIdentity session, CancellationToken ct);
    ValueTask<BeanstalkFeedResult?> FeedAsync(SelectedSessionIdentity session, BusinessSlot slot, CancellationToken ct, bool fromInventory = false);
    ValueTask AwardLeavesAsync(AccountId account, CharacterId character, DungeonRunState run, int level,
        DateTimeOffset at, CancellationToken ct);
}

public sealed record BeanstalkFeedResult(int Stage, MaterialDebit Debit);
