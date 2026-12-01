using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class EpicLootDomainService(TimeProvider clock, EpicLootRuleService rules) : IEpicLootDomainService
{
    private readonly Dictionary<DungeonRunId, Pending> active = [];

    private sealed record Pending(long RoomVersion, DungeonGroundItem Item,
        IReadOnlyList<SelectedSessionIdentity> Members, DateTimeOffset Deadline)
    {
        public Dictionary<CharacterId, bool> Votes { get; } = [];
    }

    public IReadOnlyList<DungeonRunId> PendingRuns() => [.. active.Keys];

    public EpicLootOpening TryOpen(DungeonRunState run, SelectedSessionIdentity actor, ushort drop,
        IReadOnlyList<SelectedSessionIdentity> currentMembers)
    {
        if (run.CurrentCellState.FindGroundItem(drop) is not { } item || !rules.CanRoute(item))
            return new(EpicLootOpeningStatus.OrdinaryPickup);

        if (active.TryGetValue(run.RunId, out var pending))
        {
            if (pending.RoomVersion == run.RoomVersion)
                return new(pending.Item.Number == drop
                    ? EpicLootOpeningStatus.SameDropPending : EpicLootOpeningStatus.AnotherDropPending);
            active.Remove(run.RunId);
        }

        var members = currentMembers.Where(member => IsEligible(run, member)).ToArray();
        if (!rules.CanOpen(members.Length))
            return new(EpicLootOpeningStatus.OrdinaryPickup);
        if (!members.Contains(actor))
            return new(EpicLootOpeningStatus.Ineligible);

        active.Add(run.RunId, new(run.RoomVersion, item, members, clock.GetUtcNow() + rules.VotingTime));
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

    private bool IsEligible(DungeonRunState run, SelectedSessionIdentity member) =>
        rules.CanVote(run.ReadyParticipants.Contains(member.CharacterId), run.DeadParticipants.Contains(member.CharacterId));

    private EpicLootSettlement Resolve(DungeonRunState run, Pending pending, IReadOnlyList<SelectedSessionIdentity> members)
    {
        active.Remove(run.RunId);
        var bidders = pending.Members.Where(member => pending.Votes.GetValueOrDefault(member.CharacterId)).ToArray();
        if (bidders.Length == 0)
            return new(run.RunId, pending.RoomVersion, pending.Item, members, [], null);

        var draw = rules.Draw(bidders.Length, Random.Shared.Next());
        var rolls = draw.Points.Select((points, index) => new EpicLootRoll(bidders[index], points)).ToArray();
        var winner = bidders[draw.WinnerIndex];
        var slot = run.Participants.Single(member => member.CharacterId == winner.CharacterId).Slot;
        return new(run.RunId, pending.RoomVersion, pending.Item, members, rolls, new(winner, slot));
    }
}
