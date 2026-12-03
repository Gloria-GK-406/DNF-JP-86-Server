using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class SaoTowerRuleService(ISaoTowerContentSource source) : ISaoTowerRuleService
{
    internal const int ActivityId = 214;
    public int EventId => ActivityId;
    public SaoTowerCatalog Catalog => source.Load();
    // A21's known SAO resource namespace is a cheap prefilter; the catalog remains authoritative.
    public bool Supports(int dungeonId) => dungeonId is >= 3600 and <= 3699
        && Catalog.Floors.Any(x => x.DungeonId == dungeonId);
    public SaoTowerFloor Floor(int floor) => Catalog.Floors.Single(x => x.Floor == floor);

    public int CardPrice(int floor) => CardRules.PricesByFloor[floor];

    public ClearRewardCardFace DrawCard(ClearRewardCardKind kind, ulong seed)
    {
        var prizes = kind switch
        {
            ClearRewardCardKind.Free => CardRules.Upper,
            ClearRewardCardKind.Paid => CardRules.Lower,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        var roll = new DropRandom(seed).Next(10000);
        foreach (var prize in prizes)
        {
            if (roll <= prize.Weight)
                return new(kind, [new(0, prize.Item)], Gold: 0);
            roll -= prize.Weight;
        }
        throw new InvalidDataException("The SAO prize list does not cover its declared weights.");
    }

    private SaoTowerCardRules CardRules => Catalog.ClearCards
        ?? throw new InvalidDataException("SAO card rules are missing.");
}
