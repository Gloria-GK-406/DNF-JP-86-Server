using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Marriage;

public sealed record SpouseLocation(int ChannelId, CharacterPositionState Position);

public sealed record SpouseTravelReceipt(TownAreaMember Origin, TownPositionChange Movement,
    OpeningInventoryReceipt Inventory, int ItemId, TimeSpan Cooldown);

public sealed record SpouseTravelResult(SpouseTravelReceipt? Receipt = null);

public interface IMarriageTravelDomainService
{
    ValueTask<SpouseLocation?> LocateAsync(SelectedSessionIdentity actor, uint partnerId, BusinessSlot? ticket, CancellationToken ct);
    ValueTask<SpouseTravelResult> TravelAsync(SelectedSessionIdentity actor, BusinessSlot? ticket,
        int town, int area, int x, int y, IEffectFootprintRecorder footprint, CancellationToken ct);
}
