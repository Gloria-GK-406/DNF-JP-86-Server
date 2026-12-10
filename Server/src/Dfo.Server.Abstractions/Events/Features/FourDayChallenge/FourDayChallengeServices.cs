using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Events;

public enum FourDayChallengeKind { RecommendedClears = 3, EarnedExperience = 4, Cumulative = 5 }

public sealed record FourDayChallengeReward(byte Id, FourDayChallengeKind Kind, int Required, int ItemId, int Count);

public sealed record FourDayChallengeProgress(int Round, byte Selected, int Progress, uint Claimed);

public sealed record FourDayChallengeSnapshot(FourDayChallengeProgress Progress, DateTimeOffset At);

public interface IFourDayChallengeDefinitionSource
{
    ValueTask<FourDayChallengeReward[]> ReadAsync(CancellationToken ct);
}

public interface IFourDayChallengePersistence
{
    ValueTask<bool> HasProgressAsync(string season, CancellationToken ct);
    ValueTask<FourDayChallengeProgress?> ReadAsync(string season, AccountId account, CancellationToken ct);
    ValueTask SaveAsync(string season, AccountId account, FourDayChallengeProgress progress, CancellationToken ct);
    ValueTask<bool> TryCountClearAsync(int eventId, string season, AccountId account, Guid runId, CancellationToken ct);
}

public interface IFourDayChallengeDomainService
{
    /// <summary>The client's event number; the managed event declaration and the client refresh share it.</summary>
    const int EventId = 220;

    ValueTask<FourDayChallengeSnapshot?> StateAsync(AccountId account, DateTimeOffset at, CancellationToken ct);
    ValueTask<FourDayChallengeSnapshot?> SelectAsync(AccountId account, byte id, DateTimeOffset at, CancellationToken ct);
    ValueTask<FourDayChallengeSnapshot?> ClaimAsync(AccountId account, CharacterId recipient, byte id, DateTimeOffset at, CancellationToken ct);
    ValueTask<bool> RecordClearAsync(AccountId account, Guid runId, int dungeonId, int level, DateTimeOffset at, CancellationToken ct);
    ValueTask RecordExperienceAsync(AccountId account, uint earned, DateTimeOffset at, CancellationToken ct);
}
