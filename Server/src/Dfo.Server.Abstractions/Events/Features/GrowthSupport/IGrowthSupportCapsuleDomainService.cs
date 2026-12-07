using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public enum GrowthCapsuleWishOutcome { BoxMailed, LevelUp, Unavailable, Ineligible, InsufficientShards }

public sealed record GrowthCapsuleWishResult(GrowthCapsuleWishOutcome Outcome, MaterialDebit? Debit = null,
    int? BoxItemId = null, ExperienceAward? Experience = null, CharacterSkillProtocolMirrorState? SkillPoints = null);

public interface IGrowthSupportCapsuleDomainService
{
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now, CancellationToken ct);
    ValueTask<GrowthCapsuleWishResult> WishAsync(SelectedSessionIdentity session, BusinessSlot? materialSlot, DateTimeOffset now, CancellationToken ct);
}
