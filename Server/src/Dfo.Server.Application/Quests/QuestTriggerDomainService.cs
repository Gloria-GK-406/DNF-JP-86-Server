using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Quests;

/// <summary>
/// Applies client-counted progress and binds passive-object hunt reports to the exact quest-bound run
/// that made them possible.
/// </summary>
internal sealed class QuestTriggerDomainService(
    ICharacterQuestLogDomainService logs,
    IDungeonRunQueryDomainService runs,
    IDungeonStructureRuleService structures, IDailyChallengeDomainService dailyChallenges,
    GrowthSupportRescueQuest growthSupport) : IQuestTriggerDomainService
{
    public async ValueTask<QuestAdvance> ApplyClientReportAsync(
        AccountId accountId,
        CharacterId characterId,
        QuestDefinition definition,
        byte selector,
        bool increment,
        bool isFresh,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.IsStoryBookChapter && definition.ObjectiveTypeCode == "play only" && increment)
            return QuestAdvance.Refused;
        if (definition.Grade == QuestGrade.Challenge)
        {
            var remaining = await dailyChallenges.RemainingAsync(characterId, definition.QuestId, cancellationToken).ConfigureAwait(false);
            if (remaining is not { } value) return QuestAdvance.NotCarried;
            if (value > 0 && isFresh && selector == 0 && !increment && DailyChallengeRuleService.IsClientReportedClear(definition)
                && runs.Find(characterId) is { } run
                && await dailyChallenges.AdvanceReportedClearAsync(accountId, characterId, definition.QuestId, run, cancellationToken).ConfigureAwait(false))
                return new QuestAdvance(QuestAdvanceVerdict.Advanced, new QuestTrigger(checked((uint)(value - 1))));
            return new QuestAdvance(QuestAdvanceVerdict.Unchanged, new QuestTrigger(checked((uint)value)));
        }
        var log = logs.LogOf(accountId, characterId);
        if (GrowthSupportRescueRuleService.MatchesNativeReport(definition.QuestId, selector, isFresh, increment)
            && await growthSupport.TryApplyNativeReportAsync(accountId, log, cancellationToken).ConfigureAwait(false))
            return new QuestAdvance(QuestAdvanceVerdict.Advanced, new QuestTrigger(GrowthSupportRescueRuleService.CompletedProgress));

        var authority = QuestObjectives.AuthorityOver(definition, selector);
        if (authority == QuestObjectiveAuthority.Client
            && IsHuntEnemy(definition)
            && !await MatchesCurrentQuestRunAsync(characterId, definition, selector, cancellationToken).ConfigureAwait(false))
        {
            return QuestAdvance.Refused;
        }

        return await log
            .AdvanceAsync(definition, selector, increment, cancellationToken).ConfigureAwait(false);
    }

    /// <remarks>
    /// The run that makes a passive-object report possible is the quest's own maze when the dungeon
    /// connects one to the quest -- quest 1776's object exists only in its story maze of 144, so an
    /// ordinary 144 run reporting it is refused. A dungeon connecting no maze to the quest holds the
    /// objects in its ordinary play (13503 rescues its residents in 2010's only maze), so standing in
    /// that named dungeon is the binding there.
    /// </remarks>
    private async ValueTask<bool> MatchesCurrentQuestRunAsync(
        CharacterId characterId,
        QuestDefinition definition,
        byte selector,
        CancellationToken cancellationToken)
    {
        var run = runs.Find(characterId);
        if (run is null)
            return false;
        var questBound = run.Layout.Purpose.QuestId == definition.QuestId
            && run.Layout.Purpose.QuestState == DungeonQuestConnectionState.Active;
        if (!questBound)
        {
            var dungeon = await structures.GetDefinitionAsync(run.Layout.DungeonId, cancellationToken).ConfigureAwait(false);
            if (dungeon is null || dungeon.QuestConnection?.QuestId == definition.QuestId
                || dungeon.Mazes.Any(maze => maze.QuestConnection?.QuestId == definition.QuestId))
                return false;
        }

        var targets = QuestKillObjectiveRules.Select(definition.KillObjectives, selector);
        if (targets is null)
            return false;
        foreach (var target in targets)
        {
            var inScope = target.Scope.Kind switch
            {
                QuestKillScopeKind.Dungeon => target.Scope.Id == run.Layout.DungeonId,
                // Valid in any dungeon: only the quest's own maze binds it.
                QuestKillScopeKind.AnyDungeon => questBound,
                _ => false,
            };
            // The express side quest declares exact tier 0 while DGN2006 fixes entry to tier 1.
            // Only this quest's native passive-object reports in a Sea Chase run use that pairing.
            var seaChaseTier = definition.QuestId == 12687 && run.Layout.Mode is DungeonRunMode.SeaChase
                && run.Layout.DungeonId == 2006 && target.Difficulty == 0
                && target.Target is { Kind: QuestKillTargetKind.Exact, Code: 19000 }
                && run.Difficulty == DungeonDifficulty.Adventure;
            if (target.Target.EnemyType != HuntEnemyTargetTypes.PassiveObject
                || !inScope
                || (!seaChaseTier && !QuestKillObjectiveRules.MatchesDifficulty(target, (int)run.Difficulty)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsHuntEnemy(QuestDefinition definition) =>
        string.Equals(
            definition.ObjectiveTypeCode.Trim(),
            "hunt enemy",
            StringComparison.OrdinalIgnoreCase);
}
