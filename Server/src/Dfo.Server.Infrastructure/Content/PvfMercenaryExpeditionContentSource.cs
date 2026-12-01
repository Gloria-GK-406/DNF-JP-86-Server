using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfMercenaryExpeditionContentSource(PvfArchiveProvider provider) : IMercenaryExpeditionContentSource
{
    private const string Path = "etc/mercenary.etc";
    private readonly Lazy<MercenaryContent> content = new(() => Load(provider));

    public MercenaryContent Read() => content.Value;

    private static MercenaryContent Load(PvfArchiveProvider provider)
    {
        if (!provider.IsConfigured)
            return new(3600, [], [], []);
        var archive = provider.Archive;
        var document = PvfDocument.TryOpen(archive, Path);
        if (document is null)
            return new(3600, [], [], []);

        var root = document.AtRoot();
        var seconds = root.Read(PvfField.Int32("[base time unit]"));
        var periods = root.Read(PvfField.Numbers("[mercenary reward per period]")).Chunk(2)
            .Select(pair => new MercenaryPeriod(checked((int)pair[0]), pair[1])).ToArray();
        var levels = root.Sections.Where(section => section.Name.Equals("[level base GoldItem Prob]", StringComparison.OrdinalIgnoreCase))
            .Select(section =>
            {
                var values = PvfField.Int32List(section.Name).Decode(archive, section.Values, Path);
                return new MercenaryLevelReward(values[0], values[1], values[2]);
            }).OrderBy(level => level.MinimumLevel).ToArray();

        var areas = new List<MercenaryArea>();
        var groups = new List<MercenaryRewardGroup>();
        var map = -1;
        var level = 0;
        var visible = true;
        var weight = 0;
        foreach (var section in document.Sections)
        {
            int Number() => PvfField.Int32(section.Name).Decode(archive, section.Values, Path);
            switch (section.Name)
            {
                case "[world map]": map = Number(); break;
                case "[area level]": level = Number(); break;
                case "[visible]": visible = Number() != 0; break;
                case "[reward group]": weight = section.Values[0].Value; break;
                case "[item index]":
                    var values = PvfField.Int32List(section.Name).Decode(archive, section.Values, Path);
                    groups.Add(new(weight, values.Chunk(2)
                        .Select(pair => new MercenaryWeightedItem(pair[0], pair[1])).ToArray()));
                    break;
                case "[/competition area]":
                    areas.Add(new(map, level, visible, groups.ToArray()));
                    groups.Clear();
                    map = -1;
                    level = 0;
                    visible = true;
                    break;
            }
        }

        if (seconds <= 0 || periods.Length is 0 or > 255 || areas.Count is 0 or > 255 || levels.Length == 0
            || periods.Any(period => period.Hours <= 0 || !double.IsFinite(period.Multiplier) || period.Multiplier <= 0))
            throw new InvalidDataException($"{Path}: invalid mercenary expedition rules");
        return new(seconds, periods, areas, levels);
    }
}
