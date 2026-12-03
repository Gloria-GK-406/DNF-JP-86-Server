using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public sealed record FatigueRewardProgress(int Points, bool Claimed);

public sealed record FatigueRewardState(bool Active, bool NativeWindow, int Required, FatigueRewardProgress Progress);

public enum FatigueRewardClaimStatus { Claimed, Closed, OutsideTown, InsufficientFatigue, AlreadyClaimed, ChatOnly }

public sealed record FatigueRewardClaim(FatigueRewardClaimStatus Status, FatigueRewardState State);

public interface IFatigueRewardDomainService
{
    ValueTask<FatigueRewardState> ReadAsync(AccountId account, DateTimeOffset at, CancellationToken ct);
    ValueTask<FatigueRewardClaim> ClaimAsync(SelectedSessionIdentity session, bool native, CancellationToken ct);
}

public interface IFatigueRewardPersistence
{
    ValueTask<FatigueRewardProgress?> ReadAsync(AccountId account, string season, DateOnly day, CancellationToken ct);
    ValueTask AddSpentAsync(AccountId account, string season, DateOnly day, int points, CancellationToken ct);
    ValueTask<bool> MarkClaimedAsync(AccountId account, string season, DateOnly day, int required,
        CharacterId recipient, CancellationToken ct);
}
