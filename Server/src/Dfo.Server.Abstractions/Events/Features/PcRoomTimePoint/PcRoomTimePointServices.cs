using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public sealed record PcRoomTimePointReward(int Required, int ItemId, int Count);

// Daily thresholds are in milliseconds; period thresholds count completed game days.
public sealed record PcRoomTimePointDefinition(PcRoomTimePointReward[] Daily, PcRoomTimePointReward[] Period);

public interface IPcRoomTimePointDefinitionSource
{
    PcRoomTimePointDefinition Read();
}

public interface IPcRoomTimePointEligibility
{
    bool IsEligible(AccountId account);
}

public sealed record PcRoomTimePointState(uint DailySeconds, uint CompletedDays, byte DailyClaimed, uint PeriodGrayMask);

public enum PcRoomTimePointAction { Query, Daily, Period, Unknown }

public sealed record PcRoomTimePointRequest(PcRoomTimePointAction Action, int Index);

public readonly record struct PcRoomTimePointResult(PcRoomTimePointState? State, bool Claimed = false);

public interface IPcRoomTimePointDomainService
{
    ValueTask<PcRoomTimePointState?> StateAsync(AccountId account, DateTimeOffset now, CancellationToken ct);
    ValueTask<PcRoomTimePointResult> ProcessAsync(SelectedSessionIdentity session, DateTimeOffset now,
        PcRoomTimePointRequest request, CancellationToken ct);
    (DateTimeOffset Start, DateTimeOffset End)? DepartureInterval(SelectedSessionIdentity session, DateTimeOffset now);
    ValueTask DepartAsync(AccountId account, DateTimeOffset entered, DateTimeOffset ended, CancellationToken ct);
}

public sealed record PcRoomTimePointProgress(long DailyMilliseconds, byte DailyClaimed, uint CompletedDays,
    byte PeriodClaimed, long CreditedThrough);

public interface IPcRoomTimePointPersistence
{
    ValueTask<PcRoomTimePointProgress> ProgressAsync(string season, AccountId account, long day, int maximum, CancellationToken ct);
    ValueTask AccrueAsync(string season, AccountId account, long day, long from, long until, int maximum, CancellationToken ct);
    ValueTask<bool> MarkClaimedAsync(string season, AccountId account, long day, int bit, bool period, CancellationToken ct);
    ValueTask<bool> HasProgressAsync(string season, CancellationToken ct);
}
