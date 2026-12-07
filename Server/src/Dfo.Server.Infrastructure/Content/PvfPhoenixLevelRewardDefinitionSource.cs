using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfPhoenixLevelRewardDefinitionSource(PvfArchiveProvider provider) : IPhoenixLevelRewardDefinitionSource
{
    private const string Path = "event/chn_event/chn_growsupport.evt";
    private const string LevelReward = "[levelup reward]";

    public IReadOnlyList<PhoenixLevelReward> ReadLevels()
    {
        if (!provider.IsConfigured) return [];
        var archive = provider.Archive;
        var definition = PvfDocument.TryOpen(archive, Path);
        var section = definition?.Sections.SingleOrDefault(section => section.Name == LevelReward);
        if (section is null) return [];
        var values = PvfField.Int32List(LevelReward).Decode(archive, section.Values, Path);
        if (values.Count != IPhoenixLevelRewardDefinitionSource.TierCount * 2)
            throw new InvalidDataException($"{Path}: expected seven level and item pairs.");

        var rewards = values.Chunk(2).Select(pair => new PhoenixLevelReward(pair[0], pair[1])).ToArray();
        var previous = 0;
        foreach (var reward in rewards)
        {
            if (reward.RequiredLevel <= previous || reward.RequiredLevel > byte.MaxValue || reward.ItemId <= 0)
                throw new InvalidDataException($"{Path}: invalid level reward ordering or item.");
            previous = reward.RequiredLevel;
        }
        return rewards;
    }
}
