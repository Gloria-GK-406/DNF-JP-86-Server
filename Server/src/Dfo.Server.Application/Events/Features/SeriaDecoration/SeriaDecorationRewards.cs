using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Application.Events;

internal static class SeriaDecorationRewards
{
    // The old anniversary box points to unlisted hats. These cake hats are registered in dev PVF:
    // the left column has a seven-day usable period, while the right column has no duration.
    internal static IReadOnlyDictionary<QuestJobRequirement, (int Limited, int Permanent)> ByFamily { get; } =
        new Dictionary<QuestJobRequirement, (int, int)>
        {
            [QuestJobRequirement.Swordman] = (101550614, 101550616),
            [QuestJobRequirement.Fighter] = (102550591, 102550593),
            [QuestJobRequirement.Gunner] = (104550604, 104550606),
            [QuestJobRequirement.Mage] = (106550572, 106550574),
            [QuestJobRequirement.Priest] = (108550651, 108550653),
            [QuestJobRequirement.AwakenedGunner] = (105550485, 105550487),
            [QuestJobRequirement.Thief] = (109550441, 109550443),
            [QuestJobRequirement.AwakenedFighter] = (103550352, 103550354),
            [QuestJobRequirement.AwakenedMage] = (107550270, 107550272),
            [QuestJobRequirement.AwakenedSwordman] = (112550158, 112550160),
            [QuestJobRequirement.Knight] = (413550037, 413550039),
        };
}
