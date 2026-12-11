using Dfo.Server.Data.Events;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
namespace Dfo.Server.Abstractions.Events;

public interface IJoustDefinitionSource { ValueTask<JoustDefinition> ReadAsync(CancellationToken ct); }
public interface IJoustRuleService
{
    ValueTask<(JoustDefinition? Definition,string? Error)> DefinitionAsync(CancellationToken ct);
    void ValidateSchedule(JoustSchedule schedule);
    JoustScheduleConfiguration NormalizeConfiguration(JoustScheduleConfiguration? configuration);
    void ValidateParameters(JoustGameplayParameters parameters);
    JoustKnightForecast? KnightForecast(JoustRound round, int knightIndex);
    JoustRound SetChampion(JoustRound round, int? knightIndex);
    DateTimeOffset? CurrentStart(JoustSchedule schedule, DateTimeOffset now);
    JoustRound CreateRound(string season, DateTimeOffset start, JoustScheduleConfiguration schedule, JoustDefinition definition,
        IReadOnlyList<JoustKnightStatistics>? statistics = null, int seed = 0);
    JoustKnightStatistics[] ResultStatistics(JoustRound round);
    (JoustPhase Phase, DateTimeOffset Next, int Revealed) Phase(JoustRound round, DateTimeOffset now);
    decimal Odds(JoustRound round, int knightIndex, long total, long pool);
    JoustRound FreezeOdds(JoustRound round, IReadOnlyList<JoustBet> bets);
    bool MaterialAllowed(JoustDefinition definition, ItemSnapshot item, DateTimeOffset now);
}
public interface IJoustDomainService
{
    ValueTask<JoustSettings> SettingsAsync(CancellationToken ct);
    ValueTask<JoustSettings> SaveSettingsAsync(JoustSettingsChange change,string actor,DateTimeOffset now,CancellationToken ct);
    ValueTask<JoustCurrentRound> GetCurrentRoundAsync(DateTimeOffset now,CancellationToken ct);
    ValueTask<JoustCurrentRound> SetCurrentChampionAsync(JoustChampionChange change,string actor,DateTimeOffset now,CancellationToken ct);
    ValueTask<JoustState> GetStateAsync(CharacterId character,DateTimeOffset now,CancellationToken ct);
    ValueTask<JoustKnightInfo?> GetKnightInfoAsync(int knightIndex,CancellationToken ct);
    ValueTask<JoustBetResult> BetAsync(SelectedSessionIdentity session,string requestId,int knightIndex,BusinessSlot preferredSlot,int amount,DateTimeOffset now,CancellationToken ct);
    ValueTask<JoustHistoryEntry[]> GetHistoryAsync(CancellationToken ct);
    ValueTask<JoustLifecycleResult> AdvanceLifecycleAsync(DateTimeOffset now,CancellationToken ct);
    ValueTask<bool> NeedsAdvanceAsync(DateTimeOffset now,CancellationToken ct);
}
public interface IJoustPersistence
{
    ValueTask<JoustScheduleConfiguration?> ConfigurationAsync(CancellationToken ct);
    ValueTask<bool> SaveConfigurationAsync(long expectedRevision,JoustScheduleConfiguration configuration,CancellationToken ct);
    ValueTask<JoustRound?> RoundAsync(string roundId,CancellationToken ct);
    ValueTask<JoustRound?> CurrentRoundAsync(DateTimeOffset now,CancellationToken ct);
    ValueTask<bool> HasUnsettledAsync(CancellationToken ct);
    ValueTask SaveRoundAsync(JoustRound round,CancellationToken ct);
    ValueTask<JoustRound[]> UnsettledAsync(CancellationToken ct);
    ValueTask<JoustHistoryEntry[]> HistoryAsync(CancellationToken ct);
    ValueTask<JoustHistoryEntry?> ResultAsync(string roundId,CancellationToken ct);
    ValueTask<long> NextResultIndexAsync(CancellationToken ct);
    ValueTask<JoustHistoryEntry> RecordResultAsync(JoustHistoryEntry result,CancellationToken ct);
    ValueTask<bool> HasUnrecordedResultsAsync(CancellationToken ct);
    ValueTask<JoustRound[]> UnrecordedResultsAsync(CancellationToken ct);
    ValueTask<bool> HasUnrecordedStatisticsAsync(CancellationToken ct);
    ValueTask<JoustRound[]> UnrecordedStatisticsAsync(CancellationToken ct);
    ValueTask<JoustKnightStatistics[]> KnightStatisticsAsync(CancellationToken ct);
    ValueTask<bool> RecordStatisticsAsync(string roundId, IReadOnlyList<JoustKnightStatistics> statistics, CancellationToken ct);
    ValueTask<JoustBet[]> BetsAsync(string roundId,CancellationToken ct);
    ValueTask<JoustBet?> RequestAsync(CharacterId character,string requestId,CancellationToken ct);
    ValueTask InsertBetAsync(JoustBet bet,CancellationToken ct);
}
public interface IGmJoustDomainService
{
    ValueTask<JoustSettings> SettingsAsync(string secret,CancellationToken ct);
    ValueTask<JoustSettings> SaveAsync(string secret,JoustSettingsChange change,CancellationToken ct);
    ValueTask<JoustCurrentRound> CurrentRoundAsync(string secret,CancellationToken ct);
    ValueTask<JoustCurrentRound> SetChampionAsync(string secret,JoustChampionChange change,CancellationToken ct);
}

public interface IJoustProjectionDomainService
{ ValueTask<JoustState> ReadAsync(CharacterId character, DateTimeOffset now, CancellationToken ct); }
/// <summary>The joust board a replay snapshot carries for the joust slice to redraw.</summary>
public sealed record JoustReplayState(JoustState State) : Dfo.Server.Abstractions.Effects.ManagedEventReplayState;
public enum JoustLifecycleNotificationKind { RoundStarted, PhaseChanged, RoundEnded }
public sealed record JoustLifecycleNotification(JoustState State, JoustLifecycleNotificationKind Kind)
    : Dfo.Server.Abstractions.Notifications.INotification<JoustLifecycleNotification>;
public sealed record JoustDetailsChanged(DateTimeOffset Now)
    : Dfo.Server.Abstractions.Notifications.INotification<JoustDetailsChanged>;
