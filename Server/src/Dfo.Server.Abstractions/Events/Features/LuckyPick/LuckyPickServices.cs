using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface ILuckyPickPersistence
{
    ValueTask<LuckyPickDay?> ReadDayAsync(string season, AccountId account, DateOnly day, CancellationToken ct);
    ValueTask SaveDayAsync(string season, AccountId account, DateOnly day, LuckyPickDay progress, CancellationToken ct);

    ValueTask<IReadOnlyList<LuckyPickDrawRecord>> ReadAsync(
        string season, AccountId account, DateOnly week, CancellationToken ct);

    ValueTask InsertAsync(string season, AccountId account, DateOnly week, LuckyPickDrawRecord draw, CancellationToken ct);
}

public interface ILuckyPickDomainService
{
    ValueTask RecordLoginAsync(AccountId account, DateTimeOffset at, CancellationToken ct);
    ValueTask RecordClearAsync(AccountId account, Guid runId, int dungeonId, int level, DateTimeOffset at, CancellationToken ct);

    ValueTask<LuckyPickBoard?> ReadAsync(AccountId account, DateTimeOffset at, CancellationToken ct);

    ValueTask<LuckyPickDraw> PickAsync(SelectedSessionIdentity session, ushort key, DateTimeOffset at, CancellationToken ct);
}
