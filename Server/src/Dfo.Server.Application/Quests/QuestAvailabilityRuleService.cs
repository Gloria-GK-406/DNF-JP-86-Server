using Dfo.Server.Abstractions.ExpertJobs;
using Dfo.Server.Data.ExpertJobs;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Quests;

/// <summary>Eligibility belongs to Quest; World consumes the resulting offer projection.</summary>
internal sealed class QuestAvailabilityRuleService(IQuestContentRuleService quests,
    ICreatureDefinitionSource creatures, IExpertJobRuleService expertJobs,
    RoundTableQuestPolicy? roundTable = null) : IQuestAvailabilityRuleService
{
    internal async ValueTask<QuestOfferCandidates> EvaluateOffersAsync(
        WorldContentSubject subject,
        bool useDailyCycle,
        CancellationToken cancellationToken)
    {
        var catalog = await quests.AllAsync(cancellationToken).ConfigureAwait(false);
        var trainingAvailability = await quests
            .TrainingAvailabilityAsync(cancellationToken)
            .ConfigureAwait(false);
        var equippedCreature = subject.EquippedCreatureItemId > 0
            ? await creatures.FindByEquipmentAsync(
                subject.EquippedCreatureItemId,
                cancellationToken).ConfigureAwait(false)
            : null;
        var requirement = CharacterJobFamilies.Resolve(subject.Job);
        var offerable = new List<OfferableQuestState>();
        var eligibleDailies = new List<QuestDefinition>();
        var carriedDailies = new List<QuestDefinition>();
        var hasManagedDailies = false;
        var seenQuestIds = new HashSet<int>();
        var roundTableOpen = roundTable is not null && await roundTable.IsOpenAsync(cancellationToken).ConfigureAwait(false);

        foreach (var quest in catalog)
        {
            if (quest.IsStoryBookChapter || quest.QuestId is <= 0 or > 29_999 || !seenQuestIds.Add(quest.QuestId))
                continue;
            var usesDailyOffers = useDailyCycle && IsManagedDaily(quest);
            hasManagedDailies |= usesDailyOffers;
            if (subject.CarriedQuestIds.Contains(quest.QuestId))
            {
                // Preserve an existing daily's slot even if the character has since lost its
                // ordinary offer prerequisites. Carried quests stay off the outbound offer list.
                if (usesDailyOffers)
                    carriedDailies.Add(quest);
                continue;
            }
            if (!await MeetsRequirementsAsync(quest, subject, requirement, trainingAvailability,
                    equippedCreature, roundTableOpen, cancellationToken).ConfigureAwait(false))
                continue;
            if (!IsOfferableGrade(quest.Grade)
                && !(quest.Grade == QuestGrade.Wedding && subject.EligibleWeddingQuestIds.Contains(quest.QuestId)))
                continue;
            if (usesDailyOffers)
            {
                eligibleDailies.Add(quest);
                continue;
            }
            // A repeatable quest is offered again once cleared; that is what repeatable
            // means. Excluding every cleared quest would retire the dailies permanently
            // after their first completion.
            if (!IsRepeatable(quest.Grade) && subject.ClearedQuestFlags.ContainsKey(quest.QuestId))
                continue;

            offerable.Add(Offer(quest));
        }

        return new(offerable, eligibleDailies, carriedDailies, hasManagedDailies);
    }

    // Giant Dragon and other fixed dailies keep their own lifecycle policies.
    internal static bool IsManagedDaily(QuestDefinition quest) =>
        quest is { Grade: QuestGrade.Daily, QuestId: 1994 or 4533 }
            or { Grade: QuestGrade.DailyRandom, DailyRandomGroupId: not null };

    internal static Dictionary<DailyOfferSlot, int> SelectDailyOffers(QuestOfferCandidates candidates, int seed)
    {
        var selected = new Dictionary<DailyOfferSlot, int>();
        foreach (var quest in candidates.CarriedDailies)
            selected.TryAdd(DailyOfferSlot.For(quest), quest.QuestId);
        var random = new Random(seed);
        foreach (var group in candidates.EligibleDailies.GroupBy(DailyOfferSlot.For))
        {
            if (selected.ContainsKey(group.Key))
                continue;
            var variants = group.ToArray();
            selected.Add(group.Key, variants[random.Next(variants.Length)].QuestId);
        }
        return selected;
    }

    internal static AvailableQuestEntryState ProjectSelectedOffers(
        QuestOfferCandidates candidates, IReadOnlySet<int> selected)
    {
        var carriedGroups = candidates.CarriedDailies.Select(quest => quest.DailyRandomGroupId).OfType<int>().ToHashSet();
        return new([.. candidates.Ordinary, .. candidates.EligibleDailies
            .Where(quest => selected.Contains(quest.QuestId)
                && (quest.DailyRandomGroupId is not { } group || !carriedGroups.Contains(group)))
            .Select(Offer)]);
    }

    internal sealed record QuestOfferCandidates(IReadOnlyList<OfferableQuestState> Ordinary,
        IReadOnlyList<QuestDefinition> EligibleDailies, IReadOnlyList<QuestDefinition> CarriedDailies,
        bool HasManagedDailies);

    internal readonly record struct DailyOfferSlot(bool IsGroup, int Id)
    {
        public static DailyOfferSlot For(QuestDefinition quest) =>
            quest.DailyRandomGroupId is { } group ? new(true, group) : new(false, quest.QuestId);
    }

    private static OfferableQuestState Offer(QuestDefinition quest) =>
        new(quest.QuestId, quest.Name, quest.GrowTypeRequirement ?? QuestDefinition.AnyGrowType);

    public async ValueTask<bool> MeetsRequirementsAsync(QuestDefinition quest,
        WorldContentSubject subject, CancellationToken cancellationToken)
    {
        var training = await quests.TrainingAvailabilityAsync(cancellationToken).ConfigureAwait(false);
        var creature = subject.EquippedCreatureItemId > 0
            ? await creatures.FindByEquipmentAsync(subject.EquippedCreatureItemId, cancellationToken).ConfigureAwait(false) : null;
        var roundTableOpen = RoundTableQuestPolicy.Owns(quest) && roundTable is not null
            && await roundTable.IsOpenAsync(cancellationToken).ConfigureAwait(false);
        return await MeetsRequirementsAsync(quest, subject, CharacterJobFamilies.Resolve(subject.Job), training,
            creature, roundTableOpen, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<bool> MeetsRequirementsAsync(QuestDefinition quest, WorldContentSubject subject,
        QuestJobRequirement job, IReadOnlyList<TrainingQuestAvailability> training, CreatureDefinition? creature,
        bool roundTableOpen, CancellationToken cancellationToken) => quest.IsExposedByNpc != false && quest.IsEventOnly != true
        && (!RoundTableQuestPolicy.Owns(quest) || roundTableOpen)
        && (quest.QuestId != IGiantDragonCrystalExchangeDomainService.QuestId || subject.GiantDragonCrystalExchangeAvailable)
        && (quest.QuestId != Dfo.Server.Abstractions.World.ISouthernDaleQuestDomainService.QuestId || subject.SouthernDaleQuestAvailable)
        && await MatchesExpertJobAsync(quest, subject, cancellationToken).ConfigureAwait(false)
        && MatchesTargetCharacter(quest.TargetCharacterRestriction, job)
        && MatchesTrainingAvailability(quest, subject.Level, training)
        && MatchesQuestProgress(quest, subject.ClearedQuestFlags)
        && (quest.RequiredLevel is not { } level || level.Includes(subject.Level))
        && (quest.JobRestriction is not { } restriction || restriction.IsValid
            && (restriction.IsExactAll || restriction.JobFamilies.Contains(job)))
        && MatchesGrowType(quest, subject.GrowType)
        && await MatchesCreatureRestrictionAsync(quest, subject, creature, cancellationToken).ConfigureAwait(false);

    internal static bool MayBeExpertJobQuest(QuestDefinition quest) =>
        quest.JobChangeQuestCode == 20 || DeclaresExpertJob(quest);

    public async ValueTask<bool> IsExpertJobQuestAsync(QuestDefinition quest, CancellationToken ct) =>
        DeclaresExpertJob(quest) || quest.JobChangeQuestCode == 20
            && await FindConnectedExpertJobAsync(quest.QuestId, ct).ConfigureAwait(false) is not null;

    private async ValueTask<bool> MatchesExpertJobAsync(QuestDefinition quest, WorldContentSubject subject, CancellationToken ct)
    {
        if (!MayBeExpertJobQuest(quest)) return true;
        var grant = ReadExpertJobReward(quest);
        if (grant.Present)
            return quest.JobChangeQuestCode == 20 && subject.ExpertJob == ExpertJobType.None
                && !quest.CollisionQuestIds.Any(subject.CarriedQuestIds.Contains)
                && grant.Type is { } type
                && await expertJobs.FindAsync(type, ct).ConfigureAwait(false) is { } joining
                && joining.ConnectedQuests.Contains(quest.QuestId);

        if (quest.JobChangeQuestCode == 20
            && await FindConnectedExpertJobAsync(quest.QuestId, ct).ConfigureAwait(false) is { } connected
            && subject.ExpertJob != connected)
            return false;
        return quest.ExpertJobRequirement is not { } required
            || (int)subject.ExpertJob == required.ExpertJobType
                && await expertJobs.FindAsync(subject.ExpertJob, ct).ConfigureAwait(false) is { } current
                && current.LevelAt(subject.ExpertJobExperience) >= required.MinimumLevel;
    }

    private async ValueTask<ExpertJobType?> FindConnectedExpertJobAsync(int questId, CancellationToken ct)
    {
        foreach (var type in Enum.GetValues<ExpertJobType>())
            if (type != ExpertJobType.None && await expertJobs.FindAsync(type, ct).ConfigureAwait(false) is { } definition
                && definition.ConnectedQuests.Contains(questId))
                return type;
        return null;
    }

    internal static (bool Present, ExpertJobType? Type) ReadExpertJobReward(QuestDefinition quest)
    {
        var rewards = quest.Rewards.Where(reward => reward.Kind == QuestRewardKind.ExpertJob).ToArray();
        return (rewards.Length > 0, rewards is [{ Values: [>= 1 and <= 4] award }] ? (ExpertJobType)award[0] : null);
    }

    private static bool DeclaresExpertJob(QuestDefinition quest) =>
        quest.ExpertJobRequirement is not null || ReadExpertJobReward(quest).Present;

    private static bool MatchesTargetCharacter(
        QuestTargetCharacterRestriction? restriction,
        QuestJobRequirement characterJob) =>
        restriction is null
        || restriction.IsValid
            && characterJob is not QuestJobRequirement.Unrecognized
            && restriction.JobFamilies.Contains(characterJob);

    private static bool MatchesTrainingAvailability(
        QuestDefinition quest,
        int characterLevel,
        IReadOnlyList<TrainingQuestAvailability> availability)
    {
        if (quest.Grade is not QuestGrade.Training)
            return true;
        if (quest.NpcIndex is not > 0)
            return false;

        return availability.Any(level =>
            level.CharacterLevel == characterLevel
            && level.NpcIndexes.Contains(quest.NpcIndex.Value));
    }

    private async ValueTask<bool> MatchesCreatureRestrictionAsync(
        QuestDefinition quest,
        WorldContentSubject subject,
        CreatureDefinition? equippedCreature,
        CancellationToken cancellationToken)
    {
        if (quest.CreatureKindRequirement is null)
            return true;
        if (equippedCreature is null
            || equippedCreature.CreatureId != quest.CreatureKindRequirement
            || subject.EquippedCreatureLevel <= 0)
        {
            return false;
        }

        foreach (var evolution in equippedCreature.Evolutions)
        {
            if (evolution.RequiredQuestId is not > 0
                || evolution.RequiredLevel is not > 0
                || subject.EquippedCreatureLevel < evolution.RequiredLevel)
            {
                continue;
            }

            // The target must itself resolve to creature equipment. A positive target ID
            // alone is not viable: the legacy evolution catalogue rejects that declaration
            // before it adds the current creature kind to the allowed set.
            return await creatures.CanResolveEvolutionEquipmentAsync(
                subject.EquippedCreatureItemId,
                evolution.EvolvesIntoCreatureId,
                cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    public async ValueTask<IReadOnlySet<int>?> PlanCareerChangeAsync(IReadOnlySet<int> carriedQuestIds,
        IReadOnlyList<int> trackedQuestIds, CharacterCareer before, CharacterCareer after, CancellationToken ct)
    {
        var incompatible = new HashSet<int>();
        foreach (var questId in carriedQuestIds.Union(trackedQuestIds))
        {
            var definition = await quests.FindAsync(questId, ct).ConfigureAwait(false);
            if (definition is null) continue;
            var isCarried = carriedQuestIds.Contains(questId);
            if (isCarried && definition.JobChangeQuestCode is 1 or 2 or 3) return null;
            if (!MatchesGrowType(definition, before.PackedGrowType) || MatchesGrowType(definition, after.PackedGrowType))
                continue;
            if (isCarried && definition.GiveUpRestriction is 1 or 2) return null;
            incompatible.Add(questId);
        }
        return incompatible;
    }

    private static bool MatchesGrowType(QuestDefinition quest, byte characterGrowType)
    {
        if (quest.GrowTypeRequirement is not { } requiredGrowType)
            return true;

        return quest.JobChangeQuestCode switch
        {
            2 or 3 => requiredGrowType == (characterGrowType & 0xF),
            1 or 10 or 20 => true,
            _ => requiredGrowType == characterGrowType,
        };
    }

    private static bool MatchesQuestProgress(
        QuestDefinition quest,
        IReadOnlyDictionary<int, int> clearedFlags)
    {
        if (quest.CompletedQuestPrerequisiteGroups.Count > 0
            && !quest.CompletedQuestPrerequisiteGroups.Any(
                group => group.All(clearedFlags.ContainsKey)))
        {
            return false;
        }

        foreach (var requiredAnswer in quest.RequiredQuestAnswers)
        {
            if (!clearedFlags.TryGetValue(requiredAnswer.QuestId, out var actualFlag)
                || actualFlag != requiredAnswer.AnswerIndex + 1)
            {
                return false;
            }
        }

        if (quest.CollisionQuestIds.Any(clearedFlags.ContainsKey))
            return false;

        // This standalone entry composition has no complete account-cleared quest state.
        // A declared account collision therefore cannot be decided and must fail closed.
        return quest.AccountCollisionQuestIds.Count == 0;
    }

    /// <summary>
    /// Whether the content's classification of a quest makes it offerable at all.
    /// </summary>
    /// <remarks>
    /// Reverse-engineered from the legacy quest index's selectable-grade list. The grades
    /// left out — cracks, challenges, titles, schedules, urgent, wedding and village-attack
    /// revenge — are reached some other way, and offering them in the entry list would put
    /// quests in front of characters the legacy server never shows them to.
    /// <para>
    /// A null grade is the content's explicit optional absence and is offerable. An
    /// <see cref="QuestGrade.Unrecognized"/> value, by contrast, is a declared value the
    /// neutral contract cannot decide and therefore fails closed.
    /// </para>
    /// </remarks>
    private static bool IsOfferableGrade(QuestGrade? grade) => grade is
        null
        or QuestGrade.Normal
        or QuestGrade.Training
        or QuestGrade.Side
        or QuestGrade.Sub
        or QuestGrade.Epic
        or QuestGrade.Achievement
        or QuestGrade.CommonUnique
        or QuestGrade.System
        or QuestGrade.Daily
        or QuestGrade.DailyRandom
        or QuestGrade.NormallyRepeat
        or QuestGrade.SpecialDaily;

    /// <remarks>
    /// The legacy exemption names three grades. A random daily is <em>not</em> among them,
    /// even though it is offerable, so it is excluded here too rather than grouped with the
    /// other dailies on the strength of its name.
    /// </remarks>
    private static bool IsRepeatable(QuestGrade? grade) => grade is
        QuestGrade.Daily
        or QuestGrade.NormallyRepeat
        or QuestGrade.Circle
        or QuestGrade.SpecialDaily;

}
