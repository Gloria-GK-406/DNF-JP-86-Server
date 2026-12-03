using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Characters;

public enum LuckyCharacterBurningError
{
    None,
    OutsideTown,
    InsufficientFatigue,
    Ineligible,
}

public readonly record struct LuckyCharacterBurningResult(LuckyCharacterBurningError Error, bool? Enabled = null);

public readonly record struct LuckyCharacterPlayerSubject(int Job, bool IsPvp);
public sealed record LuckyCharacterPlayerState(LuckyCharacterPeriod Period, bool? FatigueBurningEnabled);

public interface ILuckyCharacterPlayerDomainService
{
    ValueTask<LuckyCharacterPeriod> ReadRosterAsync(int listenerPort, CancellationToken ct);
    /// <summary>Projects the period and acceleration at the supplied time, using the session when no snapshot subject is supplied.</summary>
    ValueTask<LuckyCharacterPlayerState> ReadPlayerStateAsync(SelectedSessionIdentity session, DateTimeOffset at,
        LuckyCharacterPlayerSubject? snapshotSubject, CancellationToken ct);
    ValueTask<LuckyCharacterBurningResult> SetBurningAsync(SelectedSessionIdentity session, bool enabled, CancellationToken ct);
}
