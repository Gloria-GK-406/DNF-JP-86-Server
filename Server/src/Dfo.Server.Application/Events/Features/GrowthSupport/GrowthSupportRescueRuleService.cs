using System.Globalization;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportRescueRuleService(ManagedEventDeploymentSwitches switches,
    GrowthSupportPlacementTestOptions placementOptions, IDailyResetRuleService reset)
{
    internal const int QuestId = 8520;
    internal const int ObjectCode = 54526;
    internal const int CompletedProgress = 0;
    private const byte RescueSelector = 0x10;

    public bool IsConfigured => switches.IsEnabled(GrowthSupportEvent.Definition, ManagedEventSurface.TownNpc) && placementOptions.DungeonId > 0;

    public string Period(DateTimeOffset at) => reset.PeriodDay(at).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static bool IsAcceptanceArea(TownAreaKey? area) => area is { } position
        && position.TownId == GrowthSupportEvent.Guide.TownId && position.AreaId == GrowthSupportEvent.Guide.AreaId;

    public static bool MatchesNativeReport(int questId, byte selector, bool isFresh, bool increment) =>
        questId == QuestId && selector == RescueSelector && isFresh && !increment;

    public static bool IsRescueObject(int objectCode, bool isRuntimePlacement, int participantCount) =>
        participantCount == 1 && IsPlacedCapsule(objectCode, isRuntimePlacement);

    public static int? ReportTarget(DungeonRunState run, AccountId account, CharacterId character) =>
        run.Participants.Count == 1 && run.Participant?.AccountId == account && run.ReadyParticipants.Contains(character)
        && run.CurrentCellState.Objects.Any(item => !item.IsConsumed
            && IsPlacedCapsule(item.Object.Code, item.Placement is not null))
            ? ObjectCode : null;

    public static bool IsPending(int? triggerValue) => triggerValue is > CompletedProgress;

    public static bool WasAcceptedByRunStart(DateTimeOffset acceptedAt, DateTimeOffset startedAt) => acceptedAt <= startedAt;

    private static bool IsPlacedCapsule(int objectCode, bool isRuntimePlacement) => isRuntimePlacement && objectCode == ObjectCode;
}
