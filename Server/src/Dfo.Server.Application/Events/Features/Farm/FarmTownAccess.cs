using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// The farm is a private copy of one area per account, entered from Seria's room while the event is open and left
/// only for the place it was entered from.
/// </summary>
internal sealed class FarmTownAccess(IEntryPlacementRuleService placement, IContentGate gate, TimeProvider clock) : ITownAccessParticipant
{
    public byte TownId => FarmEvent.TownId;

    /// <summary>A crossing in remembers Seria's room it came from; each account farms alone in its own copy.</summary>
    internal static TownAccessRules Rules { get; } = new(FarmEvent.TownId)
    {
        ReturnPoint = TownReturnPoint.EnteredFrom, SharesTownPresence = false, InstancedPerAccount = true,
    };

    public async ValueTask<string?> RefuseArrivalAsync(SelectedSessionIdentity session, CharacterPositionState standing,
        byte areaId, CancellationToken ct) =>
        areaId != 0 || standing.TownId != TownId
            && (!await placement.IsSeriaRoomAsync(standing.TownId, standing.AreaId, ct).ConfigureAwait(false)
                || !await gate.IsAvailableAsync(GatedContent.Town(TownId), clock.GetUtcNow(), ct).ConfigureAwait(false))
            ? "活动开放时从赛丽亚房间进入牧场。"
            : null;

    public ValueTask<string?> RefuseDepartureAsync(SelectedSessionIdentity session, CharacterPositionState? returnPoint,
        byte townId, byte areaId, CancellationToken ct) =>
        ValueTask.FromResult(returnPoint is not { } home || home.TownId != townId || home.AreaId != areaId
            ? "请从牧场返回赛丽亚房间。"
            : null);
}
