using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

/// <summary>One pending shared epic award per run, accessed on the gameplay executor.</summary>
public sealed class EpicLootBallots
{
    private readonly Dictionary<DungeonRunId, Ballot> active = [];

    public static bool CanRoute(DungeonGroundItem? item) =>
        item is { OwnerCharacterId: null, IsEquipment: true, Rarity: DropRarity.Epic,
            Source.Kind: DungeonGroundItemSourceKind.ActorDeath };

    public Ballot? Find(DungeonRunId runId) => active.GetValueOrDefault(runId);

    public void Open(Ballot ballot) => active.Add(ballot.RunId, ballot);

    public Ballot[] Snapshot() => [.. active.Values];

    public void Close(Ballot ballot) => active.Remove(ballot.RunId);

    public sealed class Ballot(DungeonRunId runId, long roomVersion, DungeonGroundItem item,
        SelectedSessionIdentity[] members, DateTimeOffset deadline)
    {
        private readonly Dictionary<CharacterId, bool> votes = [];
        public DungeonRunId RunId { get; } = runId;
        public long RoomVersion { get; } = roomVersion;
        public DungeonGroundItem Item { get; } = item;
        public IReadOnlyList<SelectedSessionIdentity> Members { get; } = members;
        public DateTimeOffset Deadline { get; } = deadline;
        public bool Complete => votes.Count == Members.Count;
        public bool TryVote(SelectedSessionIdentity member, bool need) =>
            Members.Contains(member) && votes.TryAdd(member.CharacterId, need);

        public IReadOnlyList<Roll> Draw()
        {
            var bidders = Members.Where(member => votes.GetValueOrDefault(member.CharacterId)).ToArray();
            if (bidders.Length < 2)
                return bidders.Select(member => new Roll(member, 0)).ToArray();

            Roll[] rolls;
            int highest;
            do
            {
                rolls = bidders.Select(member => new Roll(member, Random.Shared.Next(1, 101))).ToArray();
                highest = rolls.Max(roll => roll.Points);
            }
            while (rolls.Count(roll => roll.Points == highest) > 1);
            return rolls;
        }
    }

    public sealed record Roll(SelectedSessionIdentity Member, int Points);
}
