using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface IDiceBoardDomainService
{
    ValueTask<DiceBoardResult> PlayAsync(SelectedSessionIdentity player, DiceBoardAction action, string? turnCode,
        CancellationToken ct);
}

public interface IDiceBoardPersistence
{
    ValueTask<DiceBoardProgress?> ReadAsync(AccountId account, string season, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, DiceBoardProgress progress, CancellationToken ct);
}
