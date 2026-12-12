using System.Collections.Immutable;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Characters;
using Microsoft.Extensions.Logging;
using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Application.Benefits;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Application.World;

/// <summary>
/// Resolves the loot plan attached to a monster while its cell is being created.
/// </summary>
/// <remarks>
/// Numbering and floor ownership belong to the dungeon run. This service reads rules and
/// current character facts, then freezes their result before the cell is published.
/// </remarks>
internal sealed partial class MonsterDropDomainService(
    IDropRuleService dropRules,
    IDropRateAdjuster adjuster,
    IQuestEnemyDropDomainService questDrops,
    ILogger<MonsterDropDomainService> logger,
    IWorldDropRuleService worldDrops,
    IMonsterDeclaredDropRuleService declaredDrops,
    IExtraDropRuleService extraDrops,
    IIndependentDropRuleService independentDrops,
    GameplayBenefitsQuery<MonsterDropContext> dropBenefits, ICharacterDomainService characters,
    IDimensionDungeonRuleService dimensions,
    IDropMaterializationRuleService materialization,
    IEnumerable<IWorldDropContribution> worldDropContributions) : IMonsterDropDomainService
{
    private readonly ImmutableArray<IWorldDropContribution> contributions = [..worldDropContributions];

    public async ValueTask<IReadOnlyList<RolledDrop>> GenerateGroundAsync(
        int monsterId, MonsterDropContext context, CancellationToken cancellationToken)
    {
        Validate(context, cancellationToken);
        var request = new MonsterDropRequest(monsterId, context);
        var result = new List<RolledDrop>();
        var multipliers = context.DrawMultipliers;
        if (context.EpicRoadEquipmentDrops is { } equipment)
        {
            if (EpicRoadRuleService.PrepareIndependentRewards(request) is not { } rewardRequest) return [];
            var drops = await IndependentAsync(rewardRequest, 0, cancellationToken).ConfigureAwait(false);
            return EpicRoadRuleService.EligibleGroundRewards(drops, equipment);
        }
        if (context.SourceType == IndependentDropSourceType.APC)
            return context.DeferIndependentDropsToDeath ? [] : ApplyDimensionEquipmentEligibility(context,
                await IndependentAsync(request, 0, cancellationToken).ConfigureAwait(false));
        result.AddRange(this.GenerateRandomDrops(request, multipliers, out var includeOrdinaryItems));
        result.AddRange(GenerateMonsterDeclared(request, multipliers));
        await ContributeAsync(request, WorldDropPosition.AfterMonsterDrops, result, cancellationToken).ConfigureAwait(false);
        if (!context.DeferIndependentDropsToDeath)
        {
            var bossEquipmentBonus = 0;
            if (context.MonsterRank == 3)
            {
                var declared = await dropBenefits.ReadAsync(context, cancellationToken, GameplayBenefitScope.Global,
                    DropBenefitScopes.Run(context.RunId)).ConfigureAwait(false);
                bossEquipmentBonus = IndependentDropRuleService.BossEquipmentBonusPercent(
                    declared.Effects<BossEquipmentDropBenefit>().ToImmutableArray());
            }
            result.AddRange(await IndependentAsync(request, bossEquipmentBonus, cancellationToken).ConfigureAwait(false));
        }
        result.AddRange(Rounds(request, DropDrawEntry.World, multipliers, worldDrops.Draw));
        await ContributeAsync(request, WorldDropPosition.AfterWorldTable, result, cancellationToken).ConfigureAwait(false);
        result.AddRange(GenerateSpecialMode(request));
        if (includeOrdinaryItems && !context.SharedEquipmentBonuses.IsDefaultOrEmpty)
            result.AddRange(GenerateSharedEquipmentBonuses(request));
        if (dimensions.HasMonsterReward(request))
            result.AddRange(await GenerateDimensionGroundAsync(request, cancellationToken).ConfigureAwait(false));
        return ApplyDimensionEquipmentEligibility(context, result);
    }

    private async ValueTask ContributeAsync(MonsterDropRequest request, WorldDropPosition position,
        List<RolledDrop> result, CancellationToken ct)
    {
        if (!request.Context.AllowsActivityMonsterDrops) return;
        foreach (var contribution in contributions)
            if (contribution.Position == position)
                result.AddRange(await contribution.DrawAsync(request, ct).ConfigureAwait(false));
    }

    private static IReadOnlyList<RolledDrop> ApplyDimensionEquipmentEligibility(
        MonsterDropContext context, IReadOnlyList<RolledDrop> drops)
    {
        if (context.DimensionOrdinaryEntrants is not { } ordinary) return drops;
        var canDropEquipment = context.Participants.Any(participant => ordinary.Contains(participant.CharacterId));
        var eligible = new List<RolledDrop>(drops.Count);
        foreach (var drop in drops)
        {
            var chronicle = drop.Kind == DropItemKind.Equipment
                && (drop.RequiresOrdinaryDimensionEntry || drop.Rarity == DropRarity.Chronicle);
            if (!chronicle) eligible.Add(drop);
            else if (canDropEquipment) eligible.Add(drop with { RequiresOrdinaryDimensionEntry = true });
        }
        return eligible;
    }

    public async ValueTask<IReadOnlyList<RolledDrop>> GeneratePersonalAsync(
        int monsterId, CharacterId characterId, MonsterDropContext context,
        CancellationToken cancellationToken)
    {
        Validate(context, cancellationToken);
        var matches = context.Participants.Where(p => p.CharacterId == characterId).ToArray();
        if (matches.Length != 1)
            throw new ArgumentException("Personal drop recipient must belong to the run.", nameof(characterId));
        return await questDrops.DrawAsync(
            QuestEnemyDropRequest.FromMonster(new MonsterDropRequest(monsterId, context)), matches[0], cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask<IReadOnlyList<RolledDrop>> GenerateIndependentAsync(
        int monsterId, MonsterDropContext context, CancellationToken cancellationToken)
    {
        Validate(context, cancellationToken);
        var drops = await IndependentAsync(new(monsterId, context), 0, cancellationToken)
            .ConfigureAwait(false);
        var selected = materialization.Rule.SelectIndependent(drops);
        if (selected.Count.Discarded > 0)
            logger.LogWarning("Independent drops of monster {MonsterId} truncated: generated={Generated} kept={Kept}",
                monsterId, selected.Count.Generated, selected.Count.Kept);
        return selected.Items;
    }

    public IReadOnlyList<RolledDrop> GeneratePersonalIndependent(int monsterId, MonsterDropContext context,
        byte playerLevel, byte recipientSlot, CancellationToken cancellationToken)
    {
        Validate(context, cancellationToken);
        if (context.Participants.Length != 1)
            throw new ArgumentException("Personal independent drops require exactly one recipient.", nameof(context));
        var request = new MonsterDropRequest(monsterId, context);
        return independentDrops.Covers(request) ? DrawIndependent(request, playerLevel, 0, recipientSlot) : [];
    }

    /// <remarks>
    /// The level is that of the generating character (the run leader for shared ground loot), not the
    /// monster's, and it is read only when the table declares a row for this source.
    /// </remarks>
    private async ValueTask<IReadOnlyList<RolledDrop>> IndependentAsync(
        MonsterDropRequest request, int growthBonusPercent, CancellationToken cancellationToken)
    {
        if (!independentDrops.Covers(request)) return [];
        var progress = await characters.Get(request.CharacterId).ProgressAsync(cancellationToken)
            .ConfigureAwait(false) ?? throw new InvalidOperationException(
                $"Independent drops: missing character {request.CharacterId}.");
        return DrawIndependent(request, progress.Level, growthBonusPercent);
    }

    private IReadOnlyList<RolledDrop> DrawIndependent(MonsterDropRequest request, byte level,
        int growthBonusPercent, byte? recipientSlot = null)
    {
        var entry = request.Context.SourceType == IndependentDropSourceType.APC
            ? DropDrawEntry.IndependentApc : DropDrawEntry.IndependentMonster;
        // At 1x each recipient keeps its original slot-derived stream. Additional rounds
        // start beyond the slot range, so one recipient cannot reuse another's stream.
        return Rounds(request, entry, request.Context.DrawMultipliers,
            round => independentDrops.Draw(round, level, growthBonusPercent),
            roundOffset: recipientSlot.GetValueOrDefault(), roundStride: recipientSlot.HasValue ? byte.MaxValue + 1 : 1).ToArray();
    }

    private static void Validate(MonsterDropContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(context.SourceType))
            throw new ArgumentOutOfRangeException(nameof(context), "Unknown drop source type.");
        if (context.RandomDropCount is < 0 or > 127)
            throw new ArgumentOutOfRangeException(nameof(context), "Random drop count must be 0..127.");
        if (context.Participants.IsDefaultOrEmpty
            || !context.Participants.Any(participant => participant.CharacterId == context.CharacterId))
            throw new ArgumentException("Drop context must include its generating character.", nameof(context));
        if (context.Participants.Select(participant => participant.CharacterId).Distinct().Count()
            != context.Participants.Length)
            throw new ArgumentException("Drop participants must have unique character identities.", nameof(context));
    }

}
