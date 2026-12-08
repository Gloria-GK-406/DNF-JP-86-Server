using System.Collections.Immutable;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

public interface IPublicUpgradeRoomDomainService
{
    bool Enabled { get; }
    PublicUpgradeRoom? Find(SelectedSessionIdentity actor);
    PublicUpgradeRoom? OwnedBy(SelectedSessionIdentity actor);
    bool IsInterrupted(SelectedSessionIdentity actor, BusinessSlot slot, int itemId);
    bool IsAwaitingCompletion(PublicUpgradeRoom room);
    PublicUpgradeRoom? Open(TownAreaMember host, ushort x, ushort y);
    IReadOnlyList<PublicUpgradeRoom> Visible(TownAreaMember member);
    PublicUpgradeRoom? Join(TownAreaMember visitor, ushort id, ushort uid);
    bool IsHere(TownAreaMember member);
    PublicUpgradeDeparture? Leave(SelectedSessionIdentity actor);
    IReadOnlyList<PublicUpgradeDeparture> RemoveDeparted();
    ValueTask<PublicUpgradeDonationReceipt?> DonateAsync(SelectedSessionIdentity donor,
        int gold, int cubes, CancellationToken ct);
    void SpendDonationAfterCommit(SelectedSessionIdentity host, ReinforcementContribution used);
    PublicUpgradeRoom? Select(SelectedSessionIdentity host, PublicUpgradeSelection selection);
    PublicUpgradeRoom? Rename(SelectedSessionIdentity host, ReadOnlySpan<byte> title);
    PublicUpgradeRoom? Start(SelectedSessionIdentity host);
    PublicUpgradeRoom? Cancel(SelectedSessionIdentity host, bool clearResult = false);
    PublicUpgradeRoom? Complete(SelectedSessionIdentity host, int itemId, EquipmentReinforcementReceipt receipt);
    IReadOnlyList<PublicUpgradeRoom> CancelExpired();
}

/// <summary>An immutable projection of the room at the time of the domain operation.</summary>
public sealed record PublicUpgradeRoom(ushort Id, TownAreaMember Host, ushort X, ushort Y)
{
    public ImmutableArray<TownAreaMember> Spectators { get; init; } = [];
    public ImmutableArray<byte> Title { get; init; } = [];
    public PublicUpgradeSelection? Selection { get; init; }
    public DateTimeOffset? WaitingUntil { get; init; }
    public PublicUpgradeResult? LastResult { get; init; }
    public int Gold { get; init; }
    public int Cubes { get; init; }
    public ReinforcementContribution Contribution => new(Gold, Cubes);
}

public sealed record PublicUpgradeDonationReceipt(int? CarriedGold, MaterialDebit? Cubes);

public sealed record PublicUpgradeSelection(BusinessSlot Slot, ItemSnapshot Item);

public sealed record PublicUpgradeResult(EquipmentReinforcementOutcome Outcome, int ItemId, byte Level);

public sealed record PublicUpgradeDeparture(PublicUpgradeRoom Room, SelectedSessionIdentity Actor,
    IReadOnlyList<SelectedSessionIdentity> Spectators);
