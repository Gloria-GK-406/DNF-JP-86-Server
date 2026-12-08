using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

/// <summary>Transient rooms and memberships, owned by the gameplay executor.</summary>
internal sealed class PublicUpgradeRooms(PublicUpgradeRuleService rules, ITownAreaDomainService towns, TimeProvider clock,
    IDomainTransactionAccessor transactions, ICharacterDomainService characters, IMaterialConsumptionDomainService materials)
    : IPublicUpgradeRoomDomainService
{
    private sealed class Room(PublicUpgradeRoom state)
    {
        public PublicUpgradeRoom State { get; set; } = state;
    }

    private readonly Dictionary<ushort, Room> rooms = [];
    private readonly Dictionary<SelectedSessionIdentity, Room> memberships = [];
    private readonly Dictionary<SelectedSessionIdentity, (PublicUpgradeSelection Selection, DateTimeOffset Until)> interrupted = [];
    private ushort nextRoom;

    public bool Enabled => rules.Enabled;

    public PublicUpgradeRoom? Find(SelectedSessionIdentity actor) => memberships.GetValueOrDefault(actor)?.State;

    public PublicUpgradeRoom? OwnedBy(SelectedSessionIdentity actor) => FindOwnedRoom(actor)?.State;

    private Room? FindOwnedRoom(SelectedSessionIdentity actor) =>
        memberships.GetValueOrDefault(actor) is { } room && room.State.Host.Session == actor ? room : null;

    public bool IsInterrupted(SelectedSessionIdentity actor, BusinessSlot slot, int itemId) =>
        interrupted.TryGetValue(actor, out var attempt) && attempt.Until > clock.GetUtcNow()
        && attempt.Selection.Slot == slot && attempt.Selection.Item.ItemId == itemId;

    public bool IsAwaitingCompletion(PublicUpgradeRoom room) => room.WaitingUntil > clock.GetUtcNow();

    public PublicUpgradeRoom? Open(TownAreaMember host, ushort x, ushort y)
    {
        if (!rules.CanOpen(host, x, y)) return null;
        if (Find(host.Session) is { } previous) return previous.Host.Session == host.Session ? previous : null;
        if (rooms.Count == ushort.MaxValue) return null;
        do { nextRoom++; } while (nextRoom == 0 || rooms.ContainsKey(nextRoom));
        var room = new Room(new(nextRoom, host, x, y));
        rooms.Add(nextRoom, room);
        memberships.Add(host.Session, room);
        return room.State;
    }

    public IReadOnlyList<PublicUpgradeRoom> Visible(TownAreaMember member) => member.SharesTownPresence
        ? rooms.Values.Select(room => room.State).Where(room => room.Host.Area == member.Area && IsHere(room.Host)).ToArray()
        : [];

    public PublicUpgradeRoom? Join(TownAreaMember visitor, ushort id, ushort uid)
    {
        if (!rooms.TryGetValue(id, out var room)) return null;
        var state = room.State;
        if (state.Host.Session.WireUserId != uid || state.Host.Area != visitor.Area
            || !visitor.SharesTownPresence || !IsHere(state.Host)) return null;
        if (memberships.TryGetValue(visitor.Session, out var previous)) return previous == room ? state : null;
        if (!rules.CanAdmitSpectator(state.Spectators.Length) || state.WaitingUntil is not null) return null;
        room.State = state with { Spectators = state.Spectators.Add(visitor) };
        memberships.Add(visitor.Session, room);
        return room.State;
    }

    public bool IsHere(TownAreaMember member) =>
        towns.Find(member.CharacterId) is { SharesTownPresence: true } current
        && current.Session == member.Session && current.VisitId == member.VisitId && current.Area == member.Area;

    public PublicUpgradeDeparture? Leave(SelectedSessionIdentity actor)
    {
        if (!memberships.Remove(actor, out var room)) return null;
        var state = room.State;
        if (state.Host.Session != actor)
        {
            room.State = state with { Spectators = state.Spectators.RemoveAll(member => member.Session == actor) };
            return new(room.State, actor, []);
        }
        rooms.Remove(state.Id);
        var spectators = state.Spectators.Select(member => member.Session).ToArray();
        foreach (var spectator in spectators) memberships.Remove(spectator);
        CancelRoom(room);
        room.State = room.State with { Gold = 0, Cubes = 0, Spectators = [] };
        return new(room.State, actor, spectators);
    }

    public IReadOnlyList<PublicUpgradeDeparture> RemoveDeparted()
    {
        var stale = rooms.Values.Select(room => room.State).SelectMany(room => room.Spectators.Prepend(room.Host))
            .Where(member => !IsHere(member)).Select(member => member.Session).ToArray();
        return stale.Select(Leave).OfType<PublicUpgradeDeparture>().ToArray();
    }

    public async ValueTask<PublicUpgradeDonationReceipt?> DonateAsync(SelectedSessionIdentity donor,
        int gold, int cubes, CancellationToken ct)
    {
        if (memberships.GetValueOrDefault(donor) is not { } room || !IsHere(room.State.Host)
            || !rules.CanDonate(room.State.Contribution, donor.AccountId == room.State.Host.Session.AccountId, gold, cubes))
            return null;

        var carriedGold = gold > 0
            ? await characters.Get(donor.CharacterId).TrySpendGoldAsync(gold, ct).ConfigureAwait(false)
            : null;
        if (gold > 0 && carriedGold is null) return null;

        MaterialDebit? debit = null;
        if (cubes > 0)
        {
            var cost = rules.CubeDonationCost(cubes);
            var result = await materials.ConsumeAsync(donor, [cost], ct).ConfigureAwait(false);
            if (!result.Success) return null;
            debit = result.Debits.Single();
        }

        ChangeBalanceAfterCommit(room, gold, cubes);
        return new(carriedGold, debit);
    }

    public void SpendDonationAfterCommit(SelectedSessionIdentity host, ReinforcementContribution used)
    {
        if (used == default) return;
        if (FindOwnedRoom(host) is not { } room || used.Gold > room.State.Gold || used.ClearCubes > room.State.Cubes
            || used.Gold < 0 || used.ClearCubes < 0)
            throw new InvalidOperationException("A room can only spend its available donations.");
        ChangeBalanceAfterCommit(room, -used.Gold, -used.ClearCubes);
    }

    private void ChangeBalanceAfterCommit(Room room, int gold, int cubes)
    {
        var transaction = transactions.Current
            ?? throw new InvalidOperationException("Public upgrade balance requires the caller's transaction.");
        transaction.RegisterAfterCommit(room, _ =>
        {
            room.State = room.State with { Gold = room.State.Gold + gold, Cubes = room.State.Cubes + cubes };
            return ValueTask.CompletedTask;
        });
    }

    public PublicUpgradeRoom? Select(SelectedSessionIdentity host, PublicUpgradeSelection selection)
    {
        if (FindOwnedRoom(host) is not { } room || room.State.WaitingUntil is not null) return null;
        return room.State = room.State with { Selection = selection, LastResult = null };
    }

    public PublicUpgradeRoom? Rename(SelectedSessionIdentity host, ReadOnlySpan<byte> title)
    {
        if (FindOwnedRoom(host) is not { } room) return null;
        return room.State = room.State with { Title = [.. title] };
    }

    public PublicUpgradeRoom? Start(SelectedSessionIdentity host)
    {
        if (FindOwnedRoom(host) is not { } room || room.State.Selection is null || room.State.WaitingUntil is not null)
            return null;
        interrupted.Remove(host);
        return room.State = room.State with { LastResult = null, WaitingUntil = rules.AttemptDeadline(clock.GetUtcNow()) };
    }

    public PublicUpgradeRoom? Cancel(SelectedSessionIdentity host, bool clearResult = false) =>
        FindOwnedRoom(host) is { } room ? CancelRoom(room, clearResult) : null;

    private PublicUpgradeRoom CancelRoom(Room room, bool clearResult = false)
    {
        var state = room.State;
        if (state.WaitingUntil is not null && state.Selection is { } selection)
            interrupted[state.Host.Session] = (selection, rules.InterruptionDeadline(clock.GetUtcNow()));
        return room.State = state with { WaitingUntil = null, LastResult = clearResult ? null : state.LastResult };
    }

    public PublicUpgradeRoom? Complete(SelectedSessionIdentity host, int itemId, EquipmentReinforcementReceipt receipt)
    {
        if (FindOwnedRoom(host) is not { } room || room.State.Selection is not { } selection
            || room.State.WaitingUntil is null || receipt.Session != host) return null;
        return room.State = room.State with
        {
            WaitingUntil = null,
            LastResult = new(receipt.Outcome, itemId, receipt.NewLevel),
            Selection = receipt.Changes.FirstOrDefault(change => change.Slot == receipt.TargetSlot)?.Core is { } item
                ? new(selection.Slot, item)
                : null,
        };
    }

    public IReadOnlyList<PublicUpgradeRoom> CancelExpired()
    {
        var now = clock.GetUtcNow();
        foreach (var actor in interrupted.Where(entry => entry.Value.Until <= now).Select(entry => entry.Key).ToArray())
            interrupted.Remove(actor);
        return rooms.Values.Where(room => room.State.WaitingUntil <= now).Select(room => CancelRoom(room)).ToArray();
    }
}
