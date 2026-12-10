using System.Text.Json;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Abstractions.Events;

public interface IGmWeeklyAttendanceDomainService
{
    ValueTask<WeeklyAttendanceSettings> SettingsAsync(string secret, CancellationToken ct);
}

public interface IWeeklyAttendanceDomainService
{
    ValueTask<WeeklyAttendanceSettings> SettingsAsync(CancellationToken ct);
    ValueTask<WeeklyAttendanceState> StateAsync(AccountId account, DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> RecordClearAsync(AccountId account, Guid runId, int dungeonId, int level, DateTimeOffset now, CancellationToken ct);
    ValueTask<AttendanceClaimResult> ClaimAsync(AccountId account, CharacterId recipient, DateTimeOffset now, CancellationToken ct);
}
public interface IWeeklyAttendanceRuleService
{
    ValueTask<(WeeklyAttendanceDefinition? Definition, string? Error)> DefinitionAsync(JsonElement? frozenRules, CancellationToken ct);
    ValueTask<string?> ItemNameAsync(int itemId, CancellationToken ct);
    ValueTask<bool> RecommendedAsync(int dungeonId, int level, CancellationToken ct);
    DateTimeOffset WeekStart(DateTimeOffset now);
}
public interface IWeeklyAttendanceDefinitionSource
{
    ValueTask<WeeklyAttendanceDefinition> ReadAsync(CancellationToken ct);
}

public interface IWeeklyAttendancePersistence
{
    ValueTask<bool> HasProgressAsync(int eventId, string season, CancellationToken ct);
    ValueTask<AttendanceProgress> ProgressAsync(int eventId, string season, AccountId account, DateTimeOffset week, CancellationToken ct);
    ValueTask<bool> CountClearAsync(int eventId, string season, AccountId account, DateTimeOffset week, Guid run,
        int target, CancellationToken ct);
    ValueTask<bool> MarkClaimedAsync(int eventId, string season, AccountId account, DateTimeOffset week, int required, int maximum, CancellationToken ct);
}
