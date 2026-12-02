using Dfo.Server.Testing;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Protocol.Game.SelectCharacter;

namespace Dfo.Server.Application.Tests.Support;

/// <summary>
/// Builds a <see cref="SelectCharacterPreparationService"/> for tests, and the entry writes that run before its snapshot,
/// defaulting every collaborator a test is not interested in.
/// </summary>
/// <remarks>
/// The handler intentionally exposes every participating domain. Funnelling test-only
/// defaults through here keeps unrelated behavior tests focused without hiding the
/// production dependency boundary.
/// </remarks>
internal static class EntryServices
{
    public static Entry Create(
        ICharacterRosterDomainService characters,
        ITestInventoryEntryServices inventory,
        ICharacterEntryStateDomainService characterEntries,
        IAccountEntryStateDomainService accountEntries,
        IWorldContentEntryDomainService? worldContent = null,
        ISkillPointDefinitionSource? skillPoints = null,
        ICharacterSkillGroupInitializer? skillInitializer = null,
        IDungeonPersistentEffectRecoveryRepository? dungeonEffects = null,
        IExpertSkillContractDefinitionSource? expertContracts = null,
        IExpertSkillContractReconciliationRepository? expertSkillReconciliation = null,
        ICreatureEquipmentLifetimeSource? creatureLifetimes = null,
        IChannelEntryDomainService? channels = null,
        IEntryPlacementRuleService? placement = null,
        ISessionAdjacentEntryDomainService? sessionAdjacent = null,
        TimeProvider? timeProvider = null)
    {
        var rules = new CharacterEntryPreparationRuleService(
            skillPoints ?? new StubSkillPointDefinitionSource(),
            expertContracts ?? new StubExpertContractDefinitionSource(),
            creatureLifetimes ?? new StubCreatureEquipmentLifetimeSource(), logger: Microsoft.Extensions.Logging.Abstractions.NullLogger<Dfo.Server.Application.Characters.CharacterEntryPreparationRuleService>.Instance);
        placement ??= new StubEntryPlacementRuleService();
        timeProvider ??= TimeProvider.System;
        var achievements = TestRequired.Absent<Dfo.Server.Abstractions.Achievements.IAchievementDomainService>();
        var titles = TestRequired.Absent<Dfo.Server.Abstractions.Achievements.ITitleBookDomainService>();
        var preparation = new SelectCharacterPreparationService(characters,
            inventory,
            inventory,
            characterEntries,
            accountEntries,
            new Dfo.Server.Application.Characters.CharacterAppearanceRuleService(),
            new EquippedCreatureQuery(),
            worldContent ?? new StubWorldContentEntryRuleService(),
            rules,
            skillInitializer is ICharacterSkillGroupReader reader ? [reader] : [],
            channels ?? new StubChannelEntryPolicy(),
            placement,
            sessionAdjacent ?? new StubSessionAdjacentEntryDomainService(),
            timeProvider, events: TestRequired.Absent<Dfo.Server.Abstractions.Events.IEventPlayerProjectionDomainService>((_, _) => ValueTask.FromResult(Dfo.Server.Data.Events.EventPlayerSnapshot.Empty)), epicBook: TestRequired.Absent<Dfo.Server.Abstractions.Inventory.IEpicBookDomainService>(), achievements: achievements, titles: titles, marriage: TestRequired.Absent<Dfo.Server.Abstractions.Marriage.IMarriageQueryDomainService>(), weddingQuests: TestRequired.Absent<Dfo.Server.Abstractions.Marriage.IMarriageQuestDomainService>(), housing: TestRequired.Absent<Dfo.Server.Abstractions.Marriage.IMarriageHousingQueryDomainService>(), capsules: TestRequired.Absent<Dfo.Server.Abstractions.Marriage.IMarriageCapsuleQueryDomainService>(), collections: TestRequired.Absent<Dfo.Server.Abstractions.Characters.ICollectionBoxDomainService>(), southern: TestRequired.Absent<Dfo.Server.Abstractions.World.ISouthernDaleQuestDomainService>(), crystalExchange: TestRequired.Absent<Dfo.Server.Abstractions.Quests.IGiantDragonCrystalExchangeDomainService>(), npcFavor: TestRequired.Absent<INpcFavorDomainService>(), strikerSelections: TestRequired.Absent<Dfo.Server.Abstractions.Characters.IAccountStrikerSelectionDomainService>((method, args) => method.Name == nameof(Dfo.Server.Abstractions.Characters.IAccountStrikerSelectionDomainService.CompleteEntryAsync) ? ValueTask.FromResult((Dfo.Server.Data.Accounts.AccountEntryState)args![2]!) : null), mercenaries: TestRequired.Absent<IMercenaryExpeditionDomainService>(), storyBooks: TestRequired.NoStoryBooks);
        return new Entry(preparation,
        [
            new DungeonEffectEntryRecoveryDomainService(dungeonEffects ?? new StubDungeonEffectRecoveryRepository(), characters),
            TestRequired.Absent<IEquipmentLockDomainService>(
                (method, _) => method.Name == "CompleteAtEntryAsync" ? ValueTask.CompletedTask : null),
            achievements,
            titles,
            TestRequired.Absent<Dfo.Server.Abstractions.Quests.IDailyChallengeDomainService>(),
            timeProvider,
            new ExpertSkillEntryReconciliationDomainService(characterEntries, rules,
                expertSkillReconciliation ?? new StubExpertSkillReconciliationRepository()),
            new CharacterSkillGroupEntryDomainService(skillInitializer is null ? [] : [skillInitializer]),
        ]);
    }

    /// <summary>The preparation service with the writes that run before its snapshot.</summary>
    internal sealed class Entry(SelectCharacterPreparationService preparation, object[] writes)
    {
        public SelectCharacterPreparationService Preparation => preparation;

        public ValueTask<ActiveCharacterState> PreflightAsync(AccountId accountId, ushort rosterIndex,
            ChannelEntryIdentity channel, CancellationToken cancellationToken) =>
            preparation.PreflightAsync(accountId, rosterIndex, channel, cancellationToken);

        /// <summary>Preflight, then the writes before the snapshot in slot order, then the snapshot read.</summary>
        public async ValueTask<SelectCharacterResult> EnterAsync(AccountId accountId, ushort slotIndex,
            ChannelEntryIdentity channel, CancellationToken cancellationToken) =>
            await EntryPreparationDriver.PrepareAsync(preparation, accountId,
                await preparation.PreflightAsync(accountId, slotIndex, channel, cancellationToken), channel,
                cancellationToken, writes);
    }
}

/// <summary>The writes a selection makes before its snapshot, each answering that it changed nothing.</summary>
/// <remarks>For a fixture whose preparation is a fixed answer, which made none of these writes either.</remarks>
internal static class SelectionPreparationWrites
{
    public static object[] Absent() =>
    [
        TestRequired.Absent<IDungeonEffectEntryRecoveryDomainService>(),
        TestRequired.Absent<IEquipmentLockDomainService>(),
        TestRequired.Absent<Dfo.Server.Abstractions.Achievements.IAchievementDomainService>(),
        TestRequired.Absent<Dfo.Server.Abstractions.Achievements.ITitleBookDomainService>(),
        TestRequired.Absent<Dfo.Server.Abstractions.Quests.IDailyChallengeDomainService>(),
        TestRequired.Absent<IExpertSkillEntryReconciliationDomainService>(),
        TestRequired.Absent<ICharacterSkillGroupEntryDomainService>(),
    ];
}

internal sealed class StubDungeonEffectRecoveryRepository : IDungeonPersistentEffectRecoveryRepository
{
    public ValueTask<DungeonPersistentEffectRecoveryOutcome> RecoverAsync(
        AccountId accountId, Dfo.Server.Data.Characters.CharacterId characterId,
        CancellationToken cancellationToken) => ValueTask.FromResult(new DungeonPersistentEffectRecoveryOutcome(0,0,0,0));
}
internal sealed class StubExpertContractDefinitionSource : IExpertSkillContractDefinitionSource
{ public IReadOnlySet<int> GetOverSkillPremiumTypes() => new HashSet<int>(); }
internal sealed class StubExpertSkillReconciliationRepository : IExpertSkillContractReconciliationRepository
{
    public ValueTask<bool> ReconcileAsync(AccountId accountId, Dfo.Server.Data.Characters.CharacterId characterId,
        IReadOnlySet<int> premiumTypes, IReadOnlyDictionary<int, SkillPointCostDefinition> definitions,
        IReadOnlyDictionary<int, byte> freeBaseline, CancellationToken cancellationToken) => ValueTask.FromResult(false);
}

internal sealed class StubCreatureEquipmentLifetimeSource : ICreatureEquipmentLifetimeSource
{
    public ValueTask<CreatureEquipmentLifetime> GetAsync(
        int itemTemplateId, DateTimeOffset preparedAt, CancellationToken cancellationToken) =>
        ValueTask.FromResult(default(CreatureEquipmentLifetime));
}

internal sealed class StubSkillPointDefinitionSource : ISkillPointDefinitionSource
{
    public ValueTask<SkillPointDefinitionSet> GetAsync(
        byte job, byte packedGrowType, byte characterLevel,
        IReadOnlyCollection<int> learnedSkillIds, CancellationToken cancellationToken) =>
        ValueTask.FromResult(new SkillPointDefinitionSet(0, 0, [],
            new Dictionary<int, SkillPointCostDefinition>()));
}

internal interface ITestInventoryEntryServices
    : ICharacterInventoryEntryDomainService, IAccountInventoryEntryDomainService;
