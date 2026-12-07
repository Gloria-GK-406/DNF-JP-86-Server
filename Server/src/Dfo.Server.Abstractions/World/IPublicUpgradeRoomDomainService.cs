using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

public interface IPublicUpgradeRoomDomainService
{
    bool Enabled { get; }
    PublicUpgradeRoom? Find(SelectedSessionIdentity actor);
    PublicUpgradeRoom? OwnedBy(SelectedSessionIdentity actor);
    bool IsInterrupted(SelectedSessionIdentity actor, short slot, int itemId);
    bool IsAwaitingCompletion(PublicUpgradeRoom room);
    PublicUpgradeRoom? Open(TownAreaMember host, ushort x, ushort y);
    IReadOnlyList<PublicUpgradeRoom> Visible(TownAreaMember member);
    PublicUpgradeRoom? Join(TownAreaMember visitor, ushort id, ushort uid);
    bool IsHere(TownAreaMember member);
    PublicUpgradeDeparture? Leave(SelectedSessionIdentity actor);
    IReadOnlyList<PublicUpgradeDeparture> RemoveDeparted();
    bool CanDonate(PublicUpgradeRoom room, int gold, int cubes);
    void AddDonationAfterCommit(PublicUpgradeRoom room, int gold, int cubes);
    void SpendDonationAfterCommit(PublicUpgradeRoom room, ReinforcementContribution used);
    bool TryStart(PublicUpgradeRoom room);
    void Cancel(PublicUpgradeRoom room);
    PublicUpgradeResult Complete(PublicUpgradeRoom room, int itemId, EquipmentReinforcementReceipt receipt);
    IReadOnlyList<PublicUpgradeRoom> CancelExpired();
}

public sealed class PublicUpgradeRoom(ushort id, TownAreaMember host, ushort x, ushort y)
{
    public ushort Id { get; } = id;
    public TownAreaMember Host { get; } = host;
    public ushort X { get; } = x;
    public ushort Y { get; } = y;
    public List<TownAreaMember> Spectators { get; } = [];
    public byte[] Title { get; set; } = [];
    public PublicUpgradeSelection? Selection { get; set; }
    public DateTimeOffset? WaitingUntil { get; set; }
    public PublicUpgradeResult? LastResult { get; set; }
    public int Gold { get; set; }
    public int Cubes { get; set; }
    public ReinforcementContribution Contribution => new(Gold, Cubes);
}

public sealed record PublicUpgradeSelection(short Slot, ItemSnapshot Item);

public sealed record PublicUpgradeResult(byte Outcome, int ItemId, byte Level);

public sealed record PublicUpgradeDeparture(PublicUpgradeRoom Room, SelectedSessionIdentity Actor,
    IReadOnlyList<SelectedSessionIdentity> Spectators);
