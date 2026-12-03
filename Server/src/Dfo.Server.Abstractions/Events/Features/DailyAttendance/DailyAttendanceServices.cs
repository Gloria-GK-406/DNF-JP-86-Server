using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Abstractions.Events;

public interface IDailyAttendanceDefinitionSource
{
    ValueTask<DailyAttendanceDefinition> ReadAsync(CancellationToken ct);
}

public interface IDailyAttendanceDomainService
{
    ValueTask<DailyAttendanceState?> StateAsync(AccountId account, DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> RecordClearAsync(AccountId account, CharacterId character, Guid run, int dungeon, int level,
        DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> ClaimAsync(AccountId account, CharacterId character, DateTimeOffset now, CancellationToken ct);
}

public readonly record struct DailyAttendanceKey(int EventId, string SeasonId, AccountId Account);

public sealed record DailyAttendanceProgress(int AttendedDays, int RecommendedClears, bool AttendedToday, int ClaimedStages)
{
    public bool HasClaimed(int stage) => (ClaimedStages & (1 << stage)) != 0;
}

public interface IDailyAttendancePersistence
{
    ValueTask<bool> HasProgressAsync(int eventId, string season, CancellationToken ct);
    ValueTask<DailyAttendanceProgress> ReadAsync(DailyAttendanceKey key, DateOnly day, CancellationToken ct);
    ValueTask<bool> ConsumeRunAsync(DailyAttendanceKey key, Guid run, CancellationToken ct);
    ValueTask SaveDayAsync(DailyAttendanceKey key, DateOnly day, int clears, bool attended, CancellationToken ct);
    ValueTask<bool> ClaimStageAsync(DailyAttendanceKey key, int stage, CancellationToken ct);
}
