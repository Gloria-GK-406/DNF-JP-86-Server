using Dfo.Server.Abstractions.Authentication;
using Dfo.Server.Data.Authentication;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Quests;
using Dfo.Server.Application.Parties;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Application.World;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;

using Dfo.Server.Abstractions.Benefits;

namespace Dfo.Server.Application.Quests;

/// <summary>What the Quests domain registers; called once from <see cref="Dfo.Server.Application.ApplicationModule"/>.</summary>
internal static class QuestsRegistration
{
    internal static IServiceCollection AddQuests(this IServiceCollection services)
    {
        // What the archive declares about quests, and the shared parameters a reward is worked
        // out from. One reader for both, because no quest outcome is decided without both.
        services.TryAddSingleton<IQuestContentRuleService, QuestContentRuleService>();
        services.TryAddSingleton<IQuestStateRuleService, QuestStateRuleService>();
        services.TryAddSingleton<IGiantDragonCrystalExchangeDomainService, GiantDragonCrystalExchangeDomainService>();
        services.TryAddSingleton<QuestOfferDomainService>();
        services.TryAddSingleton<QuestAvailabilityRuleService>();
        services.TryAddSingleton<IQuestAvailabilityRuleService>(sp => sp.GetRequiredService<QuestAvailabilityRuleService>());
        services.TryAddSingleton<IQuestFactsDomainService, QuestFactsDomainService>();
        services.TryAddSingleton<IQuestQueryDomainService, QuestQueryDomainService>();
        services.TryAddSingleton<ISeekingQuestProgressDomainService, SeekingQuestProgressDomainService>();
        services.TryAddSingleton<IQuestMaterialRequirementDomainService, QuestMaterialRequirementDomainService>();
        services.TryAddSingleton<IQuestRewardRuleService, QuestRewardRuleService>();
        services.TryAddSingleton<IQuestCompletionEffectRuleService, QuestCompletionEffectRuleService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameplayBenefitSource<QuestExperienceBenefitContext>, QuestExperienceBenefits>());
        services.TryAddSingleton<IQuestCompletionDomainService, QuestCompletionDomainService>();
        // Recomputing a session's offer list after a level or a quest moved what it is made of.
        services.TryAddSingleton<
            IQuestOfferRefreshDomainService, QuestOfferRefreshDomainService>();
        services.TryAddSingleton<IQuestAcceptanceDomainService, QuestAcceptanceDomainService>();
        services.TryAddSingleton<IStoryBookDomainService, StoryBookDomainService>();
        services.TryAddSingleton<StoryBookRuleService>();
        services.TryAddSingleton<IQuestDefinitionDomainService, QuestDefinitionDomainService>();
        services.TryAddSingleton<DailyChallengeRuleService>();
        services.TryAddSingleton<DailyChallengeDomainService>();
        services.TryAddSingleton<IDailyChallengeDomainService>(sp => sp.GetRequiredService<DailyChallengeDomainService>());
        services.TryAddSingleton<IAwakeningChallengeDomainService, AwakeningChallengeDomainService>();
        services.AddDomainEvent<DailyChallengeChanged>("quest.daily-challenge-changed", 1);
        services.AddDomainEvent<DailyChallengeDungeonSettled>("quest.daily-challenge-dungeon-settled", 1);
        services.AddDomainEvent<EquipmentDisjointedAtMachine>("inventory.equipment-disjointed-at-machine", 1);
        services.AddDomainEvent<ColorlessSkillCostPaid>("inventory.colorless-skill-cost-paid", 1);
        services.AddDomainEvent<FirstAwakeningUsed>("quest.first-awakening-used", 1);
        services.AddDomainSubscriber<DailyChallengeDungeonSettled, DailyChallengeProgressSubscriber>("quest.daily-challenge-clear", DomainEventDeliveryPolicy.Reliable);
        services.AddDomainSubscriber<Dfo.Server.Abstractions.Achievements.MonsterDefeated, DailyChallengeProgressSubscriber>(
            "quest.daily-challenge-kill", DomainEventDeliveryPolicy.Reliable);
        services.AddDomainSubscriber<EquipmentDisjointedAtMachine, DailyChallengeProgressSubscriber>(
            "quest.daily-challenge-disjoint", DomainEventDeliveryPolicy.Reliable);
        services.AddDomainSubscriber<ColorlessSkillCostPaid, DailyChallengeProgressSubscriber>(
            "quest.daily-challenge-colorless-skill", DomainEventDeliveryPolicy.Reliable);
        services.AddDomainSubscriber<FirstAwakeningUsed, DailyChallengeProgressSubscriber>(
            "quest.daily-challenge-first-awakening", DomainEventDeliveryPolicy.Reliable);
        services.AddDomainSubscriber<Dfo.Server.Abstractions.Inventory.InventoryContentsChanged, DailyChallengeProgressSubscriber>(
            "quest.daily-challenge-collection", DomainEventDeliveryPolicy.Reliable);
        services.AddDomainSubscriber<Dfo.Server.Abstractions.Achievements.QuestCompleted, DailyChallengeProgressSubscriber>(
            "quest.daily-challenge-quest", DomainEventDeliveryPolicy.Reliable);
        services.AddDomainSubscriber<DailyChallengeChanged, DailyChallengeNotificationSubscriber>(
            "quest.daily-challenge-notification", DomainEventDeliveryPolicy.LiveOnly);
        services.TryAddSingleton<IQuestClearCouponRuleService, QuestClearCouponRuleService>();
        services.TryAddSingleton<ListedQuestClearTicketRuleService>();
        services.TryAddSingleton<IQuestClearancePlanRuleService, QuestClearancePlanRuleService>();
        services.TryAddSingleton<CareerChangeQuests>();
        services.TryAddSingleton<ICharacterQuestLogDomainService, CharacterQuestLogDomainService>();
        services.TryAddSingleton<IQuestTriggerDomainService, QuestTriggerDomainService>();
        services.TryAddSingleton<IQuestProgressDomainService, QuestProgressDomainService>();
        return services;
    }
}
