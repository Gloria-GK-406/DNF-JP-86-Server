using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class TerraRaceRuleService(TerraRaceOptions options, IDungeonStructureRuleService layouts,
    IDungeonRoomActorSource actors)
{
    private const int MapId = 11016;
    private static readonly ImmutableArray<int> TargetOrder = [.. Enumerable.Range(64707, 9)];
    private static readonly ImmutableHashSet<int> Targets = TargetOrder.ToImmutableHashSet();
    private static readonly ImmutableArray<DungeonClearCondition> ClearConditions = [..
        TargetOrder.Select(code => new DungeonClearCondition(DungeonClearConditionKind.HuntMonster, [code], 1))];

    public int DailyEntries => 1;

    public bool SupportsEntry(DungeonEntryContext context) =>
        context.DungeonId == ITerraRaceDomainService.DungeonId && context.Participants.Count == 1
        && context.PracticeMode == 0 && context.RequestMode == 0 && context.MirrorQuestId is null
        && context.Facts.Intent.Kind is DungeonEntryIntentKind.Directed or DungeonEntryIntentKind.Interactive;

    public DungeonAdmissionOptions AdmissionRules { get; } = new()
    {
        RequireMinimumLevel = true,
        EnforceOrdinaryDifficulty = false,
        ConsumesFatigue = false,
        RequiredItemsOverride = options.EntryItem == 0
            ? [] : [new(options.EntryItem, 1, Consume: true) { AllowSharedMaterial = false }],
    };

    public async ValueTask<DungeonLayout> PrepareArenaAsync(string season, DungeonEntryFacts facts, int seed, CancellationToken ct)
    {
        var layout = await layouts.ResolveTopologyAsync(ITerraRaceDomainService.DungeonId, facts, seed, ct).ConfigureAwait(false);
        if (layout is null || layout.Cells.Count != 1 || layout.StartCell != layout.BossCell)
            throw new InvalidDataException("Missing Terra race arena layout.");

        var declared = await actors.GetAsync(MapId, ct).ConfigureAwait(false);
        if (!Targets.IsSubsetOf(declared.Select(actor => actor.Code)))
            throw new InvalidDataException("Missing Terra race targets.");

        var cell = layout.Cells[layout.StartCell];
        return await layouts.PrepareLayoutAsync(layout with
        {
            Mode = new DungeonRunMode.TerraRace(new(season, options.Limit, options.RewardItem, options.RewardCount)),
            Cells = new Dictionary<MazeCell, DungeonCellDefinition> { [layout.StartCell] = cell with { MapCandidates = [MapId] } },
            ConsumesFatigue = false,
            NoGiveupPenalty = true,
            RequiredCombatantCodes = Targets,
            OrderedCombatantCodes = TargetOrder,
            ClearConditions = ClearConditions,
        }, ct).ConfigureAwait(false);
    }
}
