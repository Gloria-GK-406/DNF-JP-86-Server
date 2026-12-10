using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Abstractions.Events;

public interface IBingoDomainService
{
    ValueTask<BingoResult> PlayAsync(SelectedSessionIdentity player, BingoAction action, int number, CancellationToken ct);
    ValueTask RecordClearAsync(AccountId account, CharacterId character, DungeonRunState run, int level, DateTimeOffset at, CancellationToken ct);
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity player, int npcId, DateTimeOffset at, CancellationToken ct);
}

public interface IBingoPersistence
{
    ValueTask<BingoProgress?> ReadAsync(AccountId account, string season, int week, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, int week, BingoProgress progress, CancellationToken ct);
}
