using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed record EpicLootDraw(int WinnerIndex, IReadOnlyList<int> Points);

/// <summary>Eligibility and seeded dice policy for this server's shared epic awards.</summary>
internal sealed class EpicLootRuleService
{
    public TimeSpan VotingTime => TimeSpan.FromSeconds(35);

    public bool CanRoute(DungeonGroundItem? item) =>
        item is { OwnerCharacterId: null, IsEquipment: true, Rarity: DropRarity.Epic,
            Source.Kind: DungeonGroundItemSourceKind.ActorDeath };

    public bool CanOpen(int eligibleMembers) => eligibleMembers >= 2;

    public bool CanVote(bool ready, bool dead) => ready && !dead;

    public EpicLootDraw Draw(int bidderCount, int seed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bidderCount, 1);
        if (bidderCount == 1)
            return new(0, []);

        var random = new Random(seed);
        var points = new int[bidderCount];
        int highest;
        do
        {
            for (var index = 0; index < points.Length; index++)
                points[index] = random.Next(1, 101);
            highest = points.Max();
        }
        while (points.Count(score => score == highest) > 1);

        return new(Array.IndexOf(points, highest), Array.AsReadOnly(points));
    }
}
