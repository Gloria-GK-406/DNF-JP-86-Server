using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfSaoTowerContentSource(PvfArchiveProvider provider) : ISaoTowerContentSource, Dfo.Server.Abstractions.Content.IContentWarmup
{
    private readonly Lazy<SaoTowerCatalog> catalog = new(() => Read(provider));
    public SaoTowerCatalog Load() => catalog.Value;
    public string Name => "sao-tower";

    public ValueTask<int> WarmAsync(CancellationToken cancellationToken) => ValueTask.FromResult(Load().Floors.Count);

    private static SaoTowerCatalog Read(PvfArchiveProvider provider)
    {
        var archive = provider.Archive;
        var root = PvfDocument.Open(archive, "etc/sao_towerofdespair.etc");
        var maximum = root.Read(PvfField.Int32("[top layer]", minimum: 1, maximum: 100));
        var rows = root.Read(PvfField.Int32List("[each layer matching dungeon]"));
        if (rows.Count != maximum * 3) throw new InvalidDataException("Invalid SAO floor table.");
        var listed = PvfListFile.Paths(archive, "dungeon/dungeon.lst");
        var floors = new List<SaoTowerFloor>();
        for (var i = 0; i < rows.Count; i += 3)
        {
            if (rows[i] != i / 3 + 1 || !listed.TryGetValue(rows[i + 1], out var path))
                throw new InvalidDataException("Invalid SAO dungeon binding.");
            var dgn = PvfDocument.Open(archive, "dungeon/" + path);
            var minimum = dgn.Read(PvfField.Int32("[minimum required level]", minimum: 1, maximum: 255));
            var values = dgn.Read(PvfField.Int32List("[required item]"));
            if (values.Count == 0 || values.Count % 3 != 0) throw new InvalidDataException("Invalid SAO tickets.");
            var tickets = new List<DungeonRequiredItem>();
            for (var j = 0; j < values.Count; j += 3)
            {
                if (values[j] <= 0 || values[j + 1] <= 0 || values[j + 2] != 1)
                    throw new InvalidDataException("Invalid SAO ticket cost.");
                tickets.Add(new(values[j], values[j + 1], true) { AllowSharedMaterial = false });
            }
            floors.Add(new(rows[i], rows[i + 1], minimum, tickets.AsReadOnly()));
        }
        if (floors.Select(x => x.DungeonId).Distinct().Count() != floors.Count)
            throw new InvalidDataException("Duplicate SAO dungeon binding.");
        var rewards = PvfDocument.Open(archive, "etc/sao_clearreward.etc");
        return new(floors.AsReadOnly(), rewards.Read(PvfField.Int32("[SAO first clear reward]", minimum: 1)))
        {
            ClearCards = ReadCards(rewards, maximum),
        };
    }

    private static SaoTowerCardRules ReadCards(PvfDocument rewards, int floors)
    {
        if (rewards.Read(PvfField.Int32("[SAO lower card lottery ticket]")) != 0)
            throw new InvalidDataException("SAO lower cards must declare a gold price.");

        var rows = rewards.Read(PvfField.Int32List("[SAO lower card lottery ticket info]"));
        if (rows.Count != floors * 2)
            throw new InvalidDataException("SAO lower-card price count differs from the floor count.");
        var prices = new Dictionary<int, int>(floors);
        for (var offset = 0; offset < rows.Count; offset += 2)
        {
            var floor = rows[offset];
            var price = rows[offset + 1];
            if (floor < 1 || floor > floors || price is < 1 or > ushort.MaxValue || !prices.TryAdd(floor, price))
                throw new InvalidDataException("Invalid SAO lower-card floor or price.");
        }
        return new(prices, ReadPrizes(rewards, "[SAO upper card lottery rate]"),
            ReadPrizes(rewards, "[SAO down card lottery rate]"));
    }

    private static IReadOnlyList<SaoTowerCardPrize> ReadPrizes(PvfDocument rewards, string tag)
    {
        var values = rewards.Read(PvfField.Int32List(tag));
        if (values.Count < 5 || (values.Count - 2) % 3 != 0)
            throw new InvalidDataException($"Invalid SAO card prize list {tag}.");

        // The two leading values and the separate lower-card rate block have no established role.
        var prizes = new List<SaoTowerCardPrize>();
        for (var offset = 2; offset < values.Count; offset += 3)
        {
            var item = values[offset];
            var weight = values[offset + 1];
            var count = values[offset + 2];
            if (item < 1 || weight is < 1 or > 10000 || count < 1)
                throw new InvalidDataException($"Invalid SAO card prize in {tag}.");
            prizes.Add(new(new(item, count, DropRarity.Common, Durability: 0), weight));
        }
        if (prizes.Sum(prize => (long)prize.Weight) != 10000)
            throw new InvalidDataException($"SAO card weights in {tag} must total 10000.");
        return prizes.AsReadOnly();
    }
}
