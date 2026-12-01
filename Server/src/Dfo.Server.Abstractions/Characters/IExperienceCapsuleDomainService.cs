using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Characters;

/// <summary>Account-owned honour and growth capsule settlement in the caller's transaction.</summary>
public interface IExperienceCapsuleDomainService
{
    /// <summary>The account gauge, or null when the character cannot use the capsule.</summary>
    ValueTask<uint?> ReadAsync(AccountId account, byte level, CancellationToken ct);
    ValueTask<DungeonHonourOutcome> AddAsync(AccountId account, uint experience, CancellationToken ct);
}

public interface IGrowthCapsuleClaimDomainService
{
    ValueTask<GrowthCapsuleClaimResult> ClaimAsync(SelectedSessionIdentity session, CancellationToken ct);
}

public enum GrowthCapsuleClaimFailure { Unavailable, NotInTown, InsufficientExperience }

public sealed record GrowthCapsuleClaimResult(GrowthCapsuleClaim? Reward, GrowthCapsuleClaimFailure? Failure);

public sealed record GrowthCapsuleClaim(int ItemId, int Count, ItemDeliveryReceipt Delivery);
