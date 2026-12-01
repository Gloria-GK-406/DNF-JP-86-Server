using Dfo.Server.Data.ExpertJobs;
using Dfo.Server.Abstractions.Effects;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Abstractions.Effects;

public sealed record ExperienceAwardDecision(CharacterProgressionState Before, ExperienceAward Award);
public sealed record CharacterExperienceEffect(ExperienceAwardDecision Decision) : DomainEffect;
public sealed record CharacterExperienceChange(ExperienceAward Award) : EffectChange;
public sealed record SetQuestRewardGoldEffect(int Expected, int Value) : InventoryEffect;
public sealed record QuestRewardGoldChange(int Before, int After) : EffectChange;
public sealed record SetCharacterGrowTypeEffect(byte Job, byte Expected, byte Value) : DomainEffect;
public sealed record CharacterGrowTypeChange(byte GrowType) : EffectChange;
public sealed record SetCharacterAwakeningEffect(byte Job, byte Expected, byte Value) : DomainEffect;
/// <summary>Opens one extra equipment slot; already-open slots stay open.</summary>
public sealed record OpenExtraEquipmentSlotEffect(ExtraEquipmentSlots Slot) : DomainEffect;
public sealed record ExtraEquipmentSlotChange(ExtraEquipmentSlots Slot) : EffectChange;
/// <summary>Opens the aura transmog avatar slot (光环幻化栏); an open slot stays open.</summary>
public sealed record OpenAuraSkinSlotEffect : DomainEffect;
public sealed record AuraSkinSlotChange : EffectChange;
public sealed record MaterializeSkillBuildsEffect(SkillBuildId Active, ImmutableArray<CharacterSkillBuild> Expected) : DomainEffect;
public sealed record SkillBuildsMaterializedChange : EffectChange;
public sealed record GrantBasicCharacterItemEffect(int ItemId, int Count, ItemPlacement Placement) : InventoryEffect;
public sealed record BasicCharacterItemChange(ImmutableArray<ContainerItemAddition> Additions) : EffectChange;
public sealed record QuestCompletionFacts(CharacterIdentityState Identity, CharacterProgressionState Progress,
    QuestStateFacts Quests, IReadOnlyList<ItemReference> Main, CarriedGoldRow Gold,
    CharacterSkillFacts? Skills, CharacterSkillBuilds? Builds)
{
    public IReadOnlyList<ItemReference> SharedMaterials { get; init; } = [];
    public bool DailyChallenge { get; init; }
    public IReadOnlyDictionary<int, byte> ExpertSkillGrants { get; init; } = ImmutableDictionary<int, byte>.Empty;
    public ImmutableArray<ExperienceModifier> ExperienceModifiers { get; init; } = [];
}
public sealed record QuestCompletionPlan(ushort QuestId, ImmutableArray<DomainEffect> Effects,
    ExperienceAward Award, QuestProgressSnapshot? Projection, byte? GrowType)
{
    public QuestCompletionRewardPlan? Reward { get; init; }
    public byte? Awakening { get; init; }
}
public sealed record QuestCompletionPreparation(bool Prepared, ushort QuestId, string? Objective,
    QuestCompletionPlan? Plan, QuestProgressSnapshot? Projection)
{
    public ExpertJobQuestGrant? ExpertJobGrant { get; init; }
}
public sealed record QuestCompletionReceipt(bool Finished, ushort QuestId, string? Objective,
    ExperienceAward? Award, ApplyEffectsResult? Applied, QuestProgressSnapshot? Projection, byte? GrowType)
{
    public bool MirrorCompletion { get; init; }
    public bool DailyChallenge { get; init; }
    public ExpertJobType? ExpertJob { get; init; }
    public byte? Awakening { get; init; }
}
public interface IQuestCompletionDomainService
{
    ValueTask<QuestCompletionPreparation> PrepareAsync(AccountId account, CharacterId character, ushort quest,
        ushort selection, ushort count, DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken ct, SelectedSessionIdentity? session = null);
}
public interface IQuestCompletionEffectRuleService
{
    ValueTask<QuestDefinition?> DefinitionAsync(int id, CancellationToken ct);
    QuestRewardResolution Rewards(QuestDefinition definition, QuestCompletionFacts facts, ushort selection, ushort count);
    ValueTask<ImmutableArray<CarriedQuest>> EffectiveAsync(QuestStateFacts quests, IEnumerable<ItemSnapshot> main, int gold, CancellationToken ct,
        IEnumerable<ItemSnapshot>? sharedMaterials = null);
    ValueTask<ImmutableArray<DomainEffect>> RewardsAsync(QuestCompletionRewardPlan reward, QuestCompletionFacts facts, CancellationToken ct);
    ValueTask<QuestCompletionPlan> CompleteAsync(ushort questId, QuestCompletionRewardPlan reward,
        QuestCompletionFacts facts, ImmutableArray<DomainEffect> rewards, InventoryEffectHoldingsSnapshot after, CancellationToken ct);
}
