using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record PublicUpgradeOptions(bool Enabled, byte TownId, byte AreaId, int MaxSpectators,
    int MaxGoldPerGift, int MaxCubesPerGift);

/// <summary>Transient rooms and memberships, owned by the gameplay executor.</summary>
internal sealed class PublicUpgradeRooms(PublicUpgradeOptions options, ITownAreaDomainService towns, TimeProvider clock,
    IDomainTransactionAccessor transactions)
    : IPublicUpgradeRoomDomainService
{
    private readonly Dictionary<ushort, PublicUpgradeRoom> rooms = [];
    private readonly Dictionary<SelectedSessionIdentity, PublicUpgradeRoom> memberships = [];
    private readonly Dictionary<SelectedSessionIdentity, (PublicUpgradeSelection Selection, DateTimeOffset Until)> interrupted = [];
    private ushort nextRoom;

    public bool Enabled => options.Enabled;

    public PublicUpgradeRoom? Find(SelectedSessionIdentity actor) => memberships.GetValueOrDefault(actor);

    public PublicUpgradeRoom? OwnedBy(SelectedSessionIdentity actor) =>
        Find(actor) is { } room && room.Host.Session == actor ? room : null;

    public bool IsInterrupted(SelectedSessionIdentity actor, short slot, int itemId) =>
        interrupted.TryGetValue(actor, out var attempt) && attempt.Until > clock.GetUtcNow()
        && attempt.Selection.Slot == slot && attempt.Selection.Item.ItemId == itemId;

    public bool IsAwaitingCompletion(PublicUpgradeRoom room) => room.WaitingUntil > clock.GetUtcNow();

    public PublicUpgradeRoom? Open(TownAreaMember host, ushort x, ushort y)
    {
        if (!options.Enabled || !host.SharesTownPresence || host.Area.Instance != 0
            || host.Area.TownId != options.TownId || host.Area.AreaId != options.AreaId || (x == 0 && y == 0))
            return null;
        if (Find(host.Session) is { } previous) return previous.Host.Session == host.Session ? previous : null;
        if (rooms.Count == ushort.MaxValue) return null;
        do { nextRoom++; } while (nextRoom == 0 || rooms.ContainsKey(nextRoom));
        var room = new PublicUpgradeRoom(nextRoom, host, x, y);
        rooms.Add(room.Id, room);
        memberships.Add(host.Session, room);
        return room;
    }

    public IReadOnlyList<PublicUpgradeRoom> Visible(TownAreaMember member) => member.SharesTownPresence
        ? rooms.Values.Where(room => room.Host.Area == member.Area && IsHere(room.Host)).ToArray()
        : [];

    public PublicUpgradeRoom? Join(TownAreaMember visitor, ushort id, ushort uid)
    {
        if (!rooms.TryGetValue(id, out var room) || room.Host.Session.WireUserId != uid
            || room.Host.Area != visitor.Area || !visitor.SharesTownPresence || !IsHere(room.Host)) return null;
        if (Find(visitor.Session) is { } previous) return previous == room ? room : null;
        if (room.Spectators.Count >= options.MaxSpectators || room.WaitingUntil is not null) return null;
        room.Spectators.Add(visitor);
        memberships.Add(visitor.Session, room);
        return room;
    }

    public bool IsHere(TownAreaMember member) =>
        towns.Find(member.CharacterId) is { SharesTownPresence: true } current
        && current.Session == member.Session && current.VisitId == member.VisitId && current.Area == member.Area;

    public PublicUpgradeDeparture? Leave(SelectedSessionIdentity actor)
    {
        if (!memberships.Remove(actor, out var room)) return null;
        if (room.Host.Session != actor)
        {
            room.Spectators.RemoveAll(member => member.Session == actor);
            return new(room, actor, []);
        }
        rooms.Remove(room.Id);
        room.Gold = 0;
        room.Cubes = 0;
        Cancel(room);
        var spectators = room.Spectators.Select(member => member.Session).ToArray();
        foreach (var spectator in spectators) memberships.Remove(spectator);
        room.Spectators.Clear();
        return new(room, actor, spectators);
    }

    public IReadOnlyList<PublicUpgradeDeparture> RemoveDeparted()
    {
        var stale = rooms.Values.SelectMany(room => room.Spectators.Prepend(room.Host))
            .Where(member => !IsHere(member)).Select(member => member.Session).ToArray();
        return stale.Select(Leave).OfType<PublicUpgradeDeparture>().ToArray();
    }

    public bool CanDonate(PublicUpgradeRoom room, int gold, int cubes) =>
        gold >= 0 && cubes >= 0 && (gold > 0 || cubes > 0)
        && gold <= options.MaxGoldPerGift && cubes <= options.MaxCubesPerGift
        && room.Gold <= int.MaxValue - gold && room.Cubes <= int.MaxValue - cubes;

    public void AddDonationAfterCommit(PublicUpgradeRoom room, int gold, int cubes) =>
        ChangeBalanceAfterCommit(room, gold, cubes);

    public void SpendDonationAfterCommit(PublicUpgradeRoom room, ReinforcementContribution used)
    {
        if (used != default) ChangeBalanceAfterCommit(room, -used.Gold, -used.ClearCubes);
    }

    private void ChangeBalanceAfterCommit(PublicUpgradeRoom room, int gold, int cubes)
    {
        var transaction = transactions.Current
            ?? throw new InvalidOperationException("Public upgrade balance requires the caller's transaction.");
        transaction.RegisterAfterCommit(room, _ =>
        {
            room.Gold += gold;
            room.Cubes += cubes;
            return ValueTask.CompletedTask;
        });
    }

    public bool TryStart(PublicUpgradeRoom room)
    {
        if (room.Selection is null || room.WaitingUntil is not null) return false;
        room.LastResult = null;
        room.WaitingUntil = clock.GetUtcNow().AddSeconds(30);
        interrupted.Remove(room.Host.Session);
        return true;
    }

    public void Cancel(PublicUpgradeRoom room)
    {
        if (room.WaitingUntil is not null && room.Selection is { } selection)
            interrupted[room.Host.Session] = (selection, clock.GetUtcNow().AddSeconds(30));
        room.WaitingUntil = null;
    }

    public PublicUpgradeResult Complete(PublicUpgradeRoom room, int itemId, EquipmentReinforcementReceipt receipt)
    {
        room.WaitingUntil = null;
        var outcome = receipt.Outcome switch
        {
            EquipmentReinforcementOutcome.Succeeded => (byte)0,
            EquipmentReinforcementOutcome.Destroyed => (byte)2,
            _ => (byte)1,
        };
        var result = new PublicUpgradeResult(outcome, itemId, receipt.NewLevel);
        room.LastResult = result;
        room.Selection = receipt.Changes.FirstOrDefault(change => change.Slot == receipt.TargetSlot)?.Core is { } item
            ? new(room.Selection!.Slot, item)
            : null;
        return result;
    }

    public IReadOnlyList<PublicUpgradeRoom> CancelExpired()
    {
        var now = clock.GetUtcNow();
        foreach (var actor in interrupted.Where(entry => entry.Value.Until <= now).Select(entry => entry.Key).ToArray())
            interrupted.Remove(actor);
        var expired = rooms.Values.Where(room => room.WaitingUntil <= now).ToArray();
        foreach (var room in expired) Cancel(room);
        return expired;
    }
}
