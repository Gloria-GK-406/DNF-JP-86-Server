using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Parties;

namespace Dfo.Server.Application.World;

/// <summary>Eligibility and seeded draws for shared heroic equipment.</summary>
internal sealed class GroundPickupDiceRuleService
{
    public bool CanRoute(PartyKeyKind party, DungeonGroundItem item) =>
        party is PartyKeyKind.Real && item is
        {
            OwnerCharacterId: null, IsEquipment: true, Rarity: DropRarity.Chronicle,
            Source.Kind: DungeonGroundItemSourceKind.ActorDeath,
        };

    public bool CanParticipate(bool current, bool ready, bool dead) => current && ready && !dead;

    public GroundPickupDice Draw(int itemId, CharacterId picker, IReadOnlyList<CharacterId> candidates, int seed)
    {
        if (!candidates.Contains(picker))
            return new(itemId, null, []);

        var random = new Random(seed);
        var rounds = new List<IReadOnlyList<GroundPickupRoll>>();
        var contenders = candidates;
        do
        {
            var round = contenders.Select(id => new GroundPickupRoll(id, random.Next(1, 101))).ToArray();
            rounds.Add(Array.AsReadOnly(round));
            var highest = round.Max(score => score.Points);
            contenders = round.Where(score => score.Points == highest).Select(score => score.CharacterId).ToArray();
        }
        while (contenders.Count > 1);

        return new(itemId, contenders[0], rounds.AsReadOnly());
    }
}
