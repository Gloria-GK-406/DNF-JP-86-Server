using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

/// <summary>JP86's random hell rules approved for the supported A21 dungeon set.</summary>
internal static class RandomHellRules
{
    private static readonly decimal[] DifficultyBonuses = [0.20m, 0.45m, 0.68m, 0.68m, 0.68m];
    private static readonly decimal[] PartyBonuses = [0.18m, 0.40m, 0.80m];

    internal static bool Supports(int dungeonId, int participantCount) =>
        participantCount is >= 2 and <= 4
        && dungeonId is 70 or 71 or 72 or 73 or 74 or 75 or 76 or 77 or 93 or 101 or 102 or 103 or 104;

    internal static bool CanConsider(DungeonEntryContext context) =>
        context.RequestMode == 0 && context.PracticeMode == 0
        && Supports(context.DungeonId, context.Participants.Count);

    internal static int ChancePercent(decimal interest) => interest < 63m ? 0 : (int)interest;

    internal static decimal ClearGain(int basisLevel, int highestCharacterLevel,
        DungeonDifficulty difficulty, int participantCount)
    {
        var levelDifference = Math.Abs(highestCharacterLevel - basisLevel);
        var levelRate = levelDifference <= 10 ? 1m : levelDifference < 20 ? 0.5m : 0.2m;
        return 5m * levelRate
            * (1m + DifficultyBonuses[(int)difficulty] + PartyBonuses[participantCount - 2]);
    }
}
