using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public enum LuckyCharacterBurningError
{
    None,
    OutsideTown,
    InsufficientFatigue,
    Ineligible,
}

public readonly record struct LuckyCharacterBurningResult(LuckyCharacterBurningError Error, bool? Enabled = null);

public readonly record struct LuckyCharacterClientSubject(int Job, bool IsPvp);
public sealed record LuckyCharacterClientState(LuckyCharacterPeriod Period, bool? FatigueBurningEnabled);

public interface ILuckyCharacterPlayerDomainService
{
    ValueTask<LuckyCharacterPeriod> ReadRosterAsync(int listenerPort, CancellationToken ct);
    /// <summary>Projects the period and acceleration at the supplied time, using the session when no snapshot subject is supplied.</summary>
    ValueTask<LuckyCharacterClientState> ReadClientStateAsync(SelectedSessionIdentity session, DateTimeOffset at,
        LuckyCharacterClientSubject? snapshotSubject, CancellationToken ct);
    ValueTask<LuckyCharacterBurningResult> SetBurningAsync(SelectedSessionIdentity session, bool enabled, CancellationToken ct);
}
