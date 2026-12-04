using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Events;

public interface IGrowthSupportPersistence
{
    ValueTask<bool> TryRecordRewardAsync(string seasonId, AccountId account, CharacterId character,
        int level, CancellationToken ct);
}
