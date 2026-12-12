using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Inventory;

public readonly record struct ItemCooldownKey(bool IsShared, int Value)
{
    public static ItemCooldownKey ForGroup(int cooltimeGroup) => new(true, cooltimeGroup);
    public static ItemCooldownKey ForItem(int itemId) => new(false, itemId);
}

public sealed record ConsumeFromContainerEffect(BusinessSlot Slot, int ExpectedItemId, int Count,
    byte ExpectedEquipmentLockId = 0) : InventoryEffect;
public enum ItemCooldownScope
{
    Persistent,
    SelectedSession,
}

public readonly record struct ItemCooldownPolicy(ItemCooldownKey Key, ItemCooldownScope Scope, TimeSpan Duration);

public sealed record StartItemCooldownEffect(int ItemId, ItemCooldownPolicy Policy) : DomainEffect;
public sealed record StartSpiritPotionEffect(double BonusRate, TimeSpan Duration) : DomainEffect;
public sealed record StartReinforcementPotionEffect(int ItemId, TimeSpan Duration) : DomainEffect;
public sealed record StartTownDisguiseEffect(TownDisguiseAppearance Appearance, TimeSpan Duration) : DomainEffect;
public sealed record AddPetStomachEffect(int ItemUid, int Amount) : DomainEffect;

public sealed record ContainerConsumptionChange(BusinessSlot Slot, int ItemId, int Consumed, int RemainingCount) : EffectChange;
public sealed record ItemCooldownChange(ItemCooldownKey Key, TimeSpan Duration) : EffectChange;
public sealed record SpiritPotionChange(double BonusRate, TimeSpan Duration) : EffectChange;
public sealed record ReinforcementPotionChange(int ItemId, DateTimeOffset ExpiresAt) : EffectChange;
public sealed record TownDisguiseChange : EffectChange;
public sealed record PetStomachChange(Dfo.Server.Abstractions.Creatures.CreatureRuntimeChange Change) : EffectChange;

public sealed record ItemUsePlan(ItemUsability Status, IReadOnlyList<DomainEffect> Effects);

/// <summary>What an item's registered owner settled beyond the generic receipt, for its own frames to present.</summary>
/// <remarks>The trunk carries it without reading it; each owner derives its own record and registers the frames that present it.</remarks>
public abstract record ItemUseOutcome;

public sealed record ItemUseApplication(ItemUsability Status, int ItemId, int RemainingCount, ApplyEffectsResult? Applied = null)
{
    public ItemUseOutcome? Outcome { get; init; }
    public OpeningInventoryReceipt? OpeningReceipt { get; init; }
    public Dfo.Server.Abstractions.World.ExperienceAward? ExperienceAward { get; init; }
    public CharacterSkillProtocolMirrorState? SkillPoints { get; init; }
}

public interface IItemUseEffectRuleService
{
    ValueTask<ItemUseRule?> RuleForAsync(int itemId, CancellationToken cancellationToken);
    ValueTask<ItemUseRule?> OrdinaryUseRuleAsync(int itemId, CancellationToken ct);
    ValueTask<ItemUseRule?> GuildExtensionActionRuleAsync(int itemId, CancellationToken ct);
    ValueTask<int?> GuildExtensionCostAsync(int itemId, BusinessSlot source, ItemUsePlan plan, CancellationToken ct);
    ValueTask<ItemUseRule?> LuckyStarActionRuleAsync(int itemId, CancellationToken cancellationToken);
    ItemCooldownPolicy? CooldownFor(int itemId, ItemUseRule rule, bool useSessionCooldown = false);
    ItemUsePlan Build(ItemUseRule? rule, BusinessSlot source, ItemReference item,
        ItemUseCandidate? character, int? currentPetUid, DateTimeOffset at, bool useSessionCooldown = false);
}

public interface IItemUseEffectDomainService
{
    ValueTask<ItemUseApplication> UseAsync(SelectedSessionIdentity session, BusinessSlot source,
        ItemReference item, IEffectFootprintRecorder footprint, CancellationToken cancellationToken);
    ValueTask<(ItemUseApplication Use, byte Selector)?> UseSharedEffectAsync(SelectedSessionIdentity session,
        BusinessSlot source, ItemReference item, IEffectFootprintRecorder footprint, CancellationToken cancellationToken);
    ValueTask<OpeningInventoryReceipt> UseLuckyStarActionAsync(SelectedSessionIdentity session, BusinessSlot source,
        DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken cancellationToken);
    ValueTask<OpeningInventoryReceipt> UseGuildDungeonExtensionActionAsync(SelectedSessionIdentity session, BusinessSlot source,
        DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken cancellationToken);

    /// <summary>The activity that refuses the session using a stackable item at all; null when none does.</summary>
    /// <remarks>
    /// Only a practice duel room seat refuses it; an ordinary duel room seat does not. Asked before
    /// the slot is read, so it refuses whatever the slot holds.
    /// </remarks>
    CharacterActivity? StackableUseConflict(SelectedSessionIdentity session);
}
