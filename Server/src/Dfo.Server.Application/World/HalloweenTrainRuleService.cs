using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record HalloweenTrainOptions(int MaxCandyCartBonus);

internal sealed record HalloweenTrainSettlementDecision(DateTimeOffset ReturnAt, MailAsset.Stackable? Reward);

internal sealed class HalloweenTrainRuleService(IDungeonStructureRuleService layouts, HalloweenTrainOptions options)
{
    internal const int DungeonId = 4131;
    private const int MapId = 25647;
    private const int InvitationId = 490003246;
    private const int CandyId = 490003247;
    private const int FullCourse = 6;
    private static readonly TimeSpan ResultReturnDelay = TimeSpan.FromSeconds(3);

    // Prefix totals of the six [Step Reward Count] entries in chn_halloween2016.evt.
    private static readonly int[] CandyBySectionCount = [0, 1, 3, 6, 9, 14, 20];
    private readonly int maxCandyCartBonus = Math.Clamp(options.MaxCandyCartBonus, 0, 30);

    public bool Supports(int dungeonId) => dungeonId == DungeonId;

    public DungeonEntryFailure? AdmissionRefusal(DungeonEntryContext entry)
    {
        if (!Supports(entry.DungeonId) || entry.Participants.Count != 1 || entry.RequestMode != 0
            || entry.PracticeMode != 0 || entry.MirrorQuestId is not null
            || entry.Facts.Intent is not { Kind: DungeonEntryIntentKind.Directed, DirectedDungeonId: DungeonId })
            return DungeonEntryFailure.MissingPrerequisite;
        // The A21 NPC's directed entry requests wire difficulty 3 for this activity.
        if (entry.Facts.Difficulty != DungeonDifficulty.Tier3)
            return DungeonEntryFailure.DifficultyNotUnlocked;
        return null;
    }

    public DungeonAdmissionOptions AdmissionOptions { get; } = new()
    {
        RequireMinimumLevel = true,
        EnforceOrdinaryDifficulty = false,
        ConsumesFatigue = false,
        RequiredItemsOverride = [new(InvitationId, 10, true) { AllowSharedMaterial = false }],
    };

    public async ValueTask<DungeonLayout> PrepareAsync(DungeonEntryFacts facts, int seed, CancellationToken ct)
    {
        var layout = await layouts.ResolveAsync(DungeonId, facts, seed, ct).ConfigureAwait(false);
        if (layout is null || layout.Cells.Count != 1 || layout.StartRoomMapId != MapId)
            throw new InvalidDataException($"DGN {DungeonId} requires MAP {MapId}.");

        return layout with
        {
            Mode = new DungeonRunMode.Plain(DungeonRunKind.HalloweenTrain),
            ConsumesFatigue = false,
        };
    }

    public HalloweenTrainSettlementDecision? Settlement(HalloweenTrainResult result, DateTimeOffset loadedAt, DateTimeOffset at)
    {
        if (result.Sections > FullCourse) return null;
        // Leave room for client loading alignment and the game-server command queue.
        var elapsed = at - loadedAt;
        if (elapsed < TimeSpan.FromSeconds(result.Sections == FullCourse ? 4 : 48) || elapsed > TimeSpan.FromSeconds(65))
            return null;

        var count = CandyBySectionCount[result.Sections] + (int)Math.Min(result.CandyCarts, (uint)maxCandyCartBonus);
        return new(at + ResultReturnDelay, count > 0 ? new MailAsset.Stackable(CandyId, count) : null);
    }
}
