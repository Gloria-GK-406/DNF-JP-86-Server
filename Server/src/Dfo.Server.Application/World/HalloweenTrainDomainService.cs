using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record HalloweenTrainPolicy(int MaxCandyCartBonus);

internal sealed class HalloweenTrainDomainService(
    IDungeonAdmissionDomainService admission, IDungeonVisitDomainService visits, IDungeonStructureRuleService layouts,
    IEventManagementDomainService activities, DungeonRunStore runs, IMailboxDomainService mailbox,
    HalloweenTrainPolicy policy, IDomainTransactionAccessor transactions, TimeProvider clock) : IHalloweenTrainDomainService
{
    public const int DungeonId = 4131;
    private const int MapId = 25647;
    private const int InvitationId = 490003246;
    private const int CandyId = 490003247;
    private const int FullCourse = 6;
    private static readonly TimeSpan ResultReturnDelay = TimeSpan.FromSeconds(3);

    // Prefix totals of the six [Step Reward Count] entries in chn_halloween2016.evt.
    private static readonly int[] CandyBySectionCount = [0, 1, 3, 6, 9, 14, 20];

    public bool Supports(int dungeonId) => dungeonId == DungeonId;

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext entry, CancellationToken ct)
    {
        if (!Supports(entry.DungeonId) || entry.Participants.Count != 1 || entry.RequestMode != 0
            || entry.PracticeMode != 0 || entry.MirrorQuestId is not null
            || entry.Facts.Intent is not { Kind: DungeonEntryIntentKind.Directed, DirectedDungeonId: DungeonId })
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        // The A21 NPC's directed entry requests wire difficulty 3 for this activity.
        if (entry.Facts.Difficulty != DungeonDifficulty.Tier3)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DifficultyNotUnlocked);
        if (!await activities.IsOpenAsync<HalloweenTrainEvent>(clock.GetUtcNow(), ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);

        DungeonLayout? layout;
        try
        {
            layout = await layouts.ResolveAsync(DungeonId, entry.Facts, Random.Shared.Next(), ct).ConfigureAwait(false);
        }
        catch (InvalidDataException error)
        {
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message);
        }
        if (layout is null || layout.Cells.Count != 1 || layout.StartRoomMapId != MapId)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, "DGN 4131 requires MAP 25647.");

        var runLayout = layout with
        {
            Mode = new DungeonRunMode.Plain(DungeonRunKind.HalloweenTrain),
            ConsumesFatigue = false,
        };
        return await admission.ExecuteAsync(entry, new()
        {
            RequireMinimumLevel = true,
            EnforceOrdinaryDifficulty = false,
            ConsumesFatigue = false,
            RequiredItemsOverride = [new(InvitationId, 10, true) { AllowSharedMaterial = false }],
        }, (receipt, token) => visits.EnterGrantedPartyAsync(entry.Participants, runLayout, entry.Facts, receipt, token), ct)
            .ConfigureAwait(false);
    }

    public async ValueTask<bool> SettleAsync(CharacterId character, uint sections, uint candyCarts, DateTimeOffset at, CancellationToken ct)
    {
        if (sections > FullCourse || runs.Find(character) is not
            { ModeState: DungeonRunModeState.HalloweenTrain state, Participants.Count: 1 } run
            || !run.ReadyParticipants.Contains(character) || run.DeadParticipants.Contains(character))
            return false;
        if (state.Result is { } previous)
            return previous.Sections == sections && previous.CandyCarts == candyCarts;

        // The client sends once on timer expiry or when all six pumpkins are gone. The allowance
        // covers its load/start alignment and the game-server command queue.
        var elapsed = at - state.LoadedAt;
        if (elapsed < TimeSpan.FromSeconds(sections == FullCourse ? 4 : 48) || elapsed > TimeSpan.FromSeconds(65))
            return false;

        var candy = CandyBySectionCount[sections] + (int)Math.Min(candyCarts, (uint)policy.MaxCandyCartBonus);
        var transaction = transactions.Current
            ?? throw new InvalidOperationException("Halloween train settlement requires a write transaction.");
        if (!runs.StageHalloweenTrainResult(transaction, character, run.RunId, state, new(sections, candyCarts),
                at + ResultReturnDelay))
            return false;
        if (candy > 0)
            await mailbox.SendAsync(MailBuilder.FromSystem(character)
                .WithDeliveryKey($"halloween-train:{run.RunId.Value:N}:{character.Value}")
                .WithText("万圣节特快列车", "这是你在本趟列车挑战中收集的糖果。")
                .AddStackable(CandyId, candy).Build(), ct).ConfigureAwait(false);
        return true;
    }
}
