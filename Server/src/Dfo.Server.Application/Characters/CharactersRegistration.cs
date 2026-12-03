using Dfo.Server.Application.Events;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Mail;
using Dfo.Server.Abstractions.Authentication;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Authentication;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Quests;
using Dfo.Server.Application.Parties;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Application.Users;
using Dfo.Server.Application.World;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Application.Sessions.Lifecycle;

namespace Dfo.Server.Application.Characters;

/// <summary>What the Characters domain registers; called once from <see cref="Dfo.Server.Application.ApplicationModule"/>.</summary>
internal static class CharactersRegistration
{
    internal static IServiceCollection AddCharacters(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddManagedEvent<UnlimitedFatigueEvent>();
        services.AddManagedEvent<LuckyCharacterEvent>();
        services.TryAddSingleton<ILuckyCharacterEventQuery, LuckyCharacterEventQuery>();
        services.TryAddSingleton<LuckyCharacterBenefitRuleService>();
        services.TryAddSingleton<ILuckyCharacterPlayerDomainService, LuckyCharacterPlayerDomainService>();

        services.TryAddSingleton<ICharacterVisibleSessionDomainService, CharacterVisibleSessionDomainService>();
        services.TryAddSingleton<ICharacterStatRuleService, CharacterStatRuleService>();
        services.TryAddSingleton<CharacterSkillRuleService>();
        services.TryAddSingleton<ICharacterSkillRuleService>(sp => sp.GetRequiredService<CharacterSkillRuleService>());
        services.TryAddSingleton<ISkillPointDefinitionSource>(sp => sp.GetRequiredService<CharacterSkillRuleService>());
        services.TryAddSingleton<ICollectionBoxRuleService, CollectionBoxRuleService>();
        services.TryAddSingleton<ICollectionBoxDomainService, CollectionBoxDomainService>();
        services.TryAddSingleton<KnightShieldRuleService>();
        services.TryAddSingleton<IKnightShieldDeckDomainService, KnightShieldDeckDomainService>();
        services.TryAddSingleton<IGrowthCapsuleClaimDomainService, GrowthCapsuleClaimDomainService>();
        services.TryAddSingleton<IExperienceCapsuleDomainService, ExperienceCapsuleDomainService>();

        // The rules a character's entry turns on, kept out of whatever reads or writes the rows
        // they apply to, so each can be checked without a database in reach.
        services.TryAddSingleton<AmbientStoreAccess>();
        services.TryAddSingleton<SelectedSessionPositionPersistence>();
        services.TryAddSingleton<ISelectedSessionPositionPersistence>(p => p.GetRequiredService<SelectedSessionPositionPersistence>());
        services.AddSessionDepartureParticipant<SelectedSessionPositionDepartureParticipant>();
        services.TryAddSingleton<ICharacterLocationDomainService>(p => p.GetRequiredService<SelectedSessionPositionPersistence>());
        // What a job starts with and what a creation request may ask for; and what entry
        // reconciles a character against on the way in.
        services.TryAddSingleton<ICharacterCreationRuleService, CharacterCreationRuleService>();
        services.TryAddSingleton<
            ICharacterEntryPreparationRuleService, CharacterEntryPreparationRuleService>();
        services.TryAddSingleton<IGoldLimitRuleService, GoldLimitRuleService>();
        services.TryAddSingleton<ICharacterGoldLimitUpgradeDomainService, CharacterGoldLimitUpgradeDomainService>();
        services.TryAddSingleton<ICarriedGoldRuleService, CarriedGoldRuleService>();
        // The adventure group (冒险团): one rule over the archive's table, one owner that works it out
        // from the account's characters each time it is asked.
        services.TryAddSingleton<IAdventureGroupRuleService, AdventureGroupRuleService>();
        services.TryAddSingleton<IAdventureGroupDomainService, AdventureGroupDomainService>();
        services.TryAddSingleton<IExpertSkillContractRuleService, ExpertSkillContractRuleService>();
        services.TryAddSingleton<IDungeonEffectRuleService, DungeonEffectRuleService>();
        services.TryAddSingleton<IWeaknessRuleService>(_ => new WeaknessRuleService(configuration));
        services.TryAddSingleton<IWeaknessDomainService, WeaknessDomainService>();
        services.TryAddSingleton<ICharacterDungeonDifficultyDomainService, CharacterDungeonDifficultyDomainService>();
        services.TryAddSingleton<ITutorialCompletionDomainService, TutorialCompletionDomainService>();
        services.TryAddSingleton<CharacterSkillFactsReader>();
        services.TryAddSingleton<CharacterSkillRefundService>();
        services.TryAddSingleton<ICharacterSkillDomainStoreService, CharacterSkillDomainStoreService>();
        services.TryAddSingleton<CharacterSkillStateDomainService>();
        services.TryAddSingleton<ICharacterSkillStateDomainService>(sp => sp.GetRequiredService<CharacterSkillStateDomainService>());
        services.TryAddSingleton<CareerChangeRuleService>();
        services.TryAddSingleton<CareerChangeInventory>();
        services.TryAddSingleton<ICareerChangeDomainService, CareerChangeDomainService>();
        services.TryAddSingleton<ICharacterSkillResetRuleService, CharacterSkillResetRuleService>();
        services.TryAddSingleton<ICharacterAppearanceRuleService, CharacterAppearanceRuleService>();
        services.TryAddSingleton<ICharacterAppearanceDomainService, CharacterAppearanceDomainService>();
        services.TryAddSingleton<CharacterMoodRuleService>();
        services.TryAddSingleton<ICharacterMoodDomainService, CharacterMoodDomainService>();
        services.TryAddSingleton<ICharacterOptionsDomainService, CharacterOptionsDomainService>();
        services.TryAddSingleton<ICharacterSkillLearningDomainService, CharacterSkillLearningDomainService>();
        services.TryAddSingleton<ICharacterStateProjectionDomainService, CharacterStateProjectionDomainService>();
        services.TryAddSingleton<
            ICharacterSkillPointDomainService, CharacterSkillPointDomainService>();
        // What a character being played is like right now: position, vitals, cooldowns and the
        // spirit potion, owned by the session generation that began it. The position is kept by the
        // location service, which only this runtime writes.
        services.TryAddSingleton<OnlineCharacterRuntimeDomainService>();
        services.TryAddSingleton<IOnlineCharacterRuntimeDomainService>(provider =>
            provider.GetRequiredService<OnlineCharacterRuntimeDomainService>());
        services.TryAddSingleton<ITownEntryReadinessDomainService>(provider =>
            provider.GetRequiredService<OnlineCharacterRuntimeDomainService>());
        services.TryAddSingleton<ITownDisguiseDomainService>(provider =>
            provider.GetRequiredService<OnlineCharacterRuntimeDomainService>());
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.ILuckyCharacterBurning>(provider =>
            provider.GetRequiredService<OnlineCharacterRuntimeDomainService>());
        // A character's keys and options, asked by identifier. The entry load is the only other
        // reader of those two tables and it is left alone: it builds its frames from rows it has
        // already read, and this reads the same rows for anyone who is not entry.
        services.TryAddSingleton<
            ICharacterSettingsDomainService, CharacterSettingsDomainService>();
        // Configured allowance plus persistent, business-day usage accounting.
        services.TryAddSingleton<CharacterFatigueDomainService>();
        services.TryAddSingleton<ICharacterFatigueDomainService>(sp => sp.GetRequiredService<CharacterFatigueDomainService>());
        // The character entity sits below the world and the effects; the roster, which creates and draws
        // characters, sits above initialization and appearance, which both reach the entity.
        services.TryAddSingleton<ICharacterDomainService, CharacterDomainService>();
        services.TryAddSingleton<ICharacterRosterDomainService, CharacterRosterDomainService>();
        services.TryAddSingleton<AccountStrikerRuleService>();
        services.TryAddSingleton<StrikerCharacterProjection>();
        services.TryAddSingleton<AccountStrikerDomainService>();
        services.TryAddSingleton<IAccountStrikerSkillQueryDomainService>(provider => provider.GetRequiredService<AccountStrikerDomainService>());
        services.TryAddSingleton<IAccountStrikerSelectionDomainService>(provider => provider.GetRequiredService<AccountStrikerDomainService>());
        services.TryAddSingleton<ICharacterItemUseDomainService, CharacterItemUseDomainService>();
        services.TryAddSingleton<ICharacterExperienceAwardDomainService, CharacterExperienceAwardDomainService>();
        services.TryAddSingleton<ICharacterExperienceInitializationDomainService, CharacterExperienceInitializationDomainService>();
        services.AddInternalCommandHandler<InitializeCharacterExperienceStorageCommand, CharacterExperienceScale, InitializeCharacterExperienceStorageCommandHandler>();
        services.TryAddSingleton<ISelectCharacterPreparationDomainService, SelectCharacterPreparationService>();
        // What a selection writes around its snapshot, each asked for by the entry participant of its own slot.
        services.TryAddSingleton<ISelectCharacterSpawnDomainService, SelectCharacterSpawnService>();
        services.TryAddSingleton<IDungeonEffectEntryRecoveryDomainService, DungeonEffectEntryRecoveryDomainService>();
        services.TryAddSingleton<IExpertSkillEntryReconciliationDomainService, ExpertSkillEntryReconciliationDomainService>();
        services.TryAddSingleton<ICharacterSkillGroupEntryDomainService, CharacterSkillGroupEntryDomainService>();
        services.TryAddSingleton<ICharacterCurrentStateQueryDomainService, CharacterCurrentStateQueryDomainService>();
        // Thirty-three tables: the order they are read in, and everything that makes them one
        // character.
        services.TryAddSingleton<ICharacterEntryStateRepository, CharacterEntryAssembly>();
        services.TryAddSingleton<
            ICharacterDarkKnightComboDomainService, CharacterDarkKnightComboDomainService>();
        services.TryAddSingleton<ICharacterDarkKnightComboEditDomainService, DarkKnightComboEditDomainService>();
        services.TryAddSingleton<IItemUseRuleService, ItemUseRuleService>();
        services.TryAddSingleton<ICharacterProfileEntryProjection, CharacterProfileEntryProjection>();
        services.TryAddSingleton<ICharacterSkillQuestEntryProjection, CharacterSkillQuestEntryProjection>();
        services.TryAddSingleton<ICharacterProgressionEntryProjection, CharacterProgressionEntryProjection>();
        services.TryAddSingleton<ICharacterFeatureEntryProjection, CharacterFeatureEntryProjection>();
        services.TryAddSingleton<ICharacterEntryStateDomainService, CharacterEntryStateDomainService>();
        services.TryAddSingleton<ISelectCharacterQuestEntryDomainService, SelectCharacterQuestEntryService>();
        services.TryAddSingleton<ISelectCharacterPetEntryDomainService, SelectCharacterPetEntryService>();
        // Creating an account if its login name is new, and putting its eight tables together.
        // Both are decisions, so both are here.
        // The character side's decisions. Reading and writing stayed in persistence.
        services.TryAddSingleton<ICharacterRepository, CharacterRosterService>();
        services.TryAddSingleton<CharacterRenameRuleService>();
        services.TryAddSingleton<ICharacterRenameDomainService, CharacterRenameDomainService>();
        services.TryAddSingleton<IExpertSkillContractReconciliationRepository,
            ExpertSkillContractReconciliationService>();
        services.TryAddSingleton<IDungeonPersistentEffectRecoveryRepository,
            DungeonEffectRecoveryService>();

        services.TryAddSingleton<
            IOtherCharacterDetailQueryDomainService,
            OtherCharacterDetailQueryDomainService>();
        // Who a live character is, by exact name or by identifier, for anyone showing or naming
        // another character without keeping a copy of its name.
        services.TryAddSingleton<ICharacterIdentityQueryDomainService, CharacterIdentityQueryDomainService>();
        return services;
    }
}
