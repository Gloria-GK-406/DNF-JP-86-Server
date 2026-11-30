using Dfo.Server.Data.World;

namespace Dfo.Server.Data.Inventory;

public enum AvatarDisjointRejection { None, InvalidRequest, ItemUnavailable, CannotDisjoint, InventoryFull }

public sealed record AvatarDisjointReward(BusinessSlot Slot, int Count, ItemSnapshot Item);

public sealed record AvatarDisjointReceipt(SelectedSessionIdentity Session, BusinessSlot Source,
    IReadOnlyList<AvatarDisjointReward> Rewards, DateTimeOffset At);

public sealed record AvatarDisjointResult(AvatarDisjointRejection Rejection, AvatarDisjointReceipt? Receipt = null);
