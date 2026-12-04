using System.Collections.Immutable;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public sealed record LuckyBalloonProgress(long Day, long Week, int DailyClears, int WeeklyClears, int Resets,
    ImmutableArray<int> Darts, ulong Popped);

public readonly record struct LuckyBalloonCell(byte Color, bool Popped, bool Special);

public sealed record LuckyBalloonState(ImmutableArray<int> Darts, ImmutableArray<LuckyBalloonCell> Cells,
    int WeeklyClears, int Resets, int ClearsPerReset, int WeeklyResetLimit)
{
    public bool Complete => Cells.All(cell => cell.Popped);
}

public enum LuckyBalloonActionKind { Invalid, Status, Throw, Reset }
public readonly record struct LuckyBalloonAction(LuckyBalloonActionKind Kind, int Color = 0);
public enum LuckyBalloonOutcome { Status, Hit, Reset, Closed, NotInTown, NoDart, NoTarget, ResetUnavailable, Duplicate, Invalid }
public sealed record LuckyBalloonResult(LuckyBalloonOutcome Outcome, LuckyBalloonState? State = null,
    int Popped = 0, int RewardedColors = 0);

public interface ILuckyBalloonDomainService
{
    ValueTask<LuckyBalloonState?> StateAsync(AccountId account, DateTimeOffset at, CancellationToken ct);
    ValueTask<LuckyBalloonResult> PlayAsync(SelectedSessionIdentity player, LuckyBalloonAction action, DateTimeOffset at, CancellationToken ct);
    ValueTask RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset at, CancellationToken ct);
}

public interface ILuckyBalloonPersistence
{
    ValueTask<LuckyBalloonProgress?> ReadAsync(AccountId account, string season, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, LuckyBalloonProgress progress, CancellationToken ct);
}
