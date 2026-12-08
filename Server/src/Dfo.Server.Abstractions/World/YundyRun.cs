using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

public static class YundyRun
{
    public const int ManagedEventId = 2504;
    public const int DungeonId = 6001;
    public const int ShopNpcId = 20203;
    public const int ShopId = 101214;
    public const int RewardItemId = 490003423;
    public const DungeonDifficulty Difficulty = DungeonDifficulty.Adventure;
}

public sealed record YundyRunRules(int LimitSeconds, int MaxPickups, int FinishBonus, bool GrantRewards);

public enum YundyRunReportKind : byte { Progress = 1, Result = 2, Signal = 3 }

public readonly record struct YundyRunReport(YundyRunReportKind Kind, uint Pending, uint Total, uint Bonus);

public sealed record YundyRunResult(bool Finished, int Collected, int Awarded, TimeSpan Duration, int Mailed = 0);

public interface IYundyRunDomainService
{
    ValueTask<byte?> ReadRemainingEntriesAsync(AccountId account, DateTimeOffset now, CancellationToken ct);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
    ValueTask<YundyRunResult?> ReportAsync(SelectedSessionIdentity session, YundyRunReport report, CancellationToken ct);
    ValueTask<NpcShopPurchaseResult> ExchangeAsync(SelectedSessionIdentity session, int offer, IEffectFootprintRecorder footprint,
        CancellationToken ct);
}

public interface IYundyRunAdmissionStore
{
    ValueTask<int> ReadConsumedAsync(AccountId account, DateOnly day, CancellationToken ct);
    ValueTask<bool> TryConsumeAsync(AccountId account, DateOnly day, DungeonRunId run, int limit, CancellationToken ct);
}
