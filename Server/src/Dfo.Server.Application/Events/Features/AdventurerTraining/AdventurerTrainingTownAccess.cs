using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// The training house is entered from Seria's room of the configured town by a character of the minimum level while
/// the event is open, and left only for the place it was entered from; the return point stays as it was.
/// </summary>
internal sealed class AdventurerTrainingTownAccess(AdventurerTrainingRuleService rules, IEntryPlacementRuleService placement,
    IContentGate gate, ICharacterDomainService characters, TimeProvider clock)
    : ITownAccessParticipant
{
    private const string Refusal = "活动开放时，请由符合等级要求的角色从赛丽亚房间的「我的幸福小家」进入。";

    public byte TownId => AdventurerTrainingEvent.ActivityTown;

    internal static TownAccessRules Rules { get; } = new(AdventurerTrainingEvent.ActivityTown) { ReturnPoint = TownReturnPoint.Kept };

    public async ValueTask<string?> RefuseArrivalAsync(SelectedSessionIdentity session, CharacterPositionState standing,
        byte areaId, CancellationToken ct) =>
        standing.TownId != TownId
        && (areaId != 0 || !rules.IsEntrySourceTown(standing.TownId)
            || !await placement.IsSeriaRoomAsync(standing.TownId, standing.AreaId, ct).ConfigureAwait(false)
            || !await gate.IsAvailableAsync(GatedContent.Town(TownId), clock.GetUtcNow(), ct).ConfigureAwait(false)
            || await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } character
            || !rules.MeetsMinimumLevel(character.Level))
            ? Refusal
            : null;

    public ValueTask<string?> RefuseDepartureAsync(SelectedSessionIdentity session, CharacterPositionState? returnPoint,
        byte townId, byte areaId, CancellationToken ct) =>
        ValueTask.FromResult(returnPoint is not { } home || home.TownId != townId || home.AreaId != areaId
            ? Refusal
            : null);
}
