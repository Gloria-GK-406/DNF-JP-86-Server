using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class EpicLootDomainService(TimeProvider clock) : IEpicLootDomainService
{
    private static readonly TimeSpan VotingTime = TimeSpan.FromSeconds(35);
    private readonly Dictionary<DungeonRunId, Pending> active = [];

    private sealed record Pending(long RoomVersion, DungeonGroundItem Item,
        IReadOnlyList<SelectedSessionIdentity> Members, DateTimeOffset Deadline)
    {
        public Dictionary<CharacterId, bool> Votes { get; } = [];
    }

    public IReadOnlyList<DungeonRunId> PendingRuns() => [.. active.Keys];

    internal static bool CanRoute(DungeonGroundItem? item) =>
        item is { OwnerCharacterId: null, IsEquipment: true, Rarity: DropRarity.Epic,
            Source.Kind: DungeonGroundItemSourceKind.ActorDeath };

    public EpicLootOpening TryOpen(DungeonRunState run, SelectedSessionIdentity actor, ushort drop,
        IReadOnlyList<SelectedSessionIdentity> currentMembers)
    {
        if (run.CurrentCellState.FindGroundItem(drop) is not { } item || !CanRoute(item))
            return new(EpicLootOpeningStatus.OrdinaryPickup);

        if (active.TryGetValue(run.RunId, out var pending))
        {
            if (pending.RoomVersion == run.RoomVersion)
                return new(pending.Item.Number == drop
                    ? EpicLootOpeningStatus.SameDropPending : EpicLootOpeningStatus.AnotherDropPending);
            active.Remove(run.RunId);
        }

        var members = currentMembers.Where(member => IsEligible(run, member)).ToArray();
        if (members.Length < 2)
            return new(EpicLootOpeningStatus.OrdinaryPickup);
        if (!members.Contains(actor))
            return new(EpicLootOpeningStatus.Ineligible);

        active.Add(run.RunId, new(run.RoomVersion, item, members, clock.GetUtcNow() + VotingTime));
        return new(EpicLootOpeningStatus.Opened) { ItemId = item.ItemId, Members = members };
    }

    public EpicLootChoice Choose(DungeonRunState run, SelectedSessionIdentity actor, bool need,
        IReadOnlyList<SelectedSessionIdentity> currentMembers)
    {
        if (!active.TryGetValue(run.RunId, out var pending) || !pending.Members.Contains(actor))
            return new(false, null);

        var advance = Advance(run.RunId, run, currentMembers);
        if (!active.ContainsKey(run.RunId))
            return new(false, advance);

        if (!pending.Votes.TryAdd(actor.CharacterId, need))
            return new(false, null);

        var settlement = pending.Votes.Count == pending.Members.Count ? Resolve(run, pending, pending.Members) : null;
        return new(true, settlement);
    }

    public EpicLootSettlement? Advance(DungeonRunId runId, DungeonRunState? run,
        IReadOnlyList<SelectedSessionIdentity> currentMembers)
    {
        if (!active.TryGetValue(runId, out var pending))
            return null;
        if (run is null || run.RoomVersion != pending.RoomVersion)
        {
            active.Remove(runId);
            return null;
        }

        var members = currentMembers.Where(pending.Members.Contains).ToArray();
        if (members.Length != pending.Members.Count
            || run.CurrentCellState.FindGroundItem(pending.Item.Number) != pending.Item
            || members.Any(member => !IsEligible(run, member)))
        {
            active.Remove(runId);
            return new(runId, pending.RoomVersion, pending.Item, members, [], null, Cancelled: true);
        }

        return clock.GetUtcNow() >= pending.Deadline ? Resolve(run, pending, members) : null;
    }

    private static bool IsEligible(DungeonRunState run, SelectedSessionIdentity member) =>
        run.ReadyParticipants.Contains(member.CharacterId) && !run.DeadParticipants.Contains(member.CharacterId);

    private EpicLootSettlement Resolve(DungeonRunState run, Pending pending, IReadOnlyList<SelectedSessionIdentity> members)
    {
        active.Remove(run.RunId);
        var bidders = pending.Members.Where(member => pending.Votes.GetValueOrDefault(member.CharacterId)).ToArray();
        if (bidders.Length == 0)
            return new(run.RunId, pending.RoomVersion, pending.Item, members, [], null);

        var rolls = bidders.Length == 1 ? [] : Draw(bidders);
        var winner = rolls.Length == 0 ? bidders[0] : rolls.MaxBy(roll => roll.Points)!.Member;
        var slot = run.Participants.Single(member => member.CharacterId == winner.CharacterId).Slot;
        return new(run.RunId, pending.RoomVersion, pending.Item, members, rolls, new(winner, slot));
    }

    private static EpicLootRoll[] Draw(SelectedSessionIdentity[] bidders)
    {
        EpicLootRoll[] rolls;
        int highest;
        do
        {
            rolls = bidders.Select(member => new EpicLootRoll(member, Random.Shared.Next(1, 101))).ToArray();
            highest = rolls.Max(roll => roll.Points);
        }
        while (rolls.Count(roll => roll.Points == highest) > 1);
        return rolls;
    }
}
