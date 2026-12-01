using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Parties;

namespace Dfo.Server.Application.World;

internal static class AncientGateRules
{
    private static readonly decimal[] ClearGains = [5m, 5.9m, 7m, 9m];

    internal static int? VariantOf(int dungeonId) => dungeonId switch
    {
        33 => 5040,
        1500 => 5041,
        1501 => 5042,
        1502 => 5043,
        1504 => 5044,
        1506 => 5045,
        1507 => 5046,
        >= 200 and <= 206 => 5047 + (dungeonId - 200),
        _ => null,
    };

    internal static bool IsVariant(int dungeonId) => dungeonId is >= 5040 and <= 5053;

    internal static bool IsGuardian(DungeonLayout layout, int mapId, int monsterCode)
    {
        if (layout.AncientGateVariantDungeonId is not (>= 5040 and <= 5053) || layout.IsPractice)
            return false;
        var variant = layout.AncientGateVariantDungeonId.Value - 5040;
        var soul = variant >= 7;
        return mapId == 55809 + 2 * (variant % 7) + (soul ? 1 : 0)
            && monsterCode == (soul ? 59275 : 59272);
    }

    internal static int ChancePercent(decimal interest) => interest < 83 ? 0 : (int)interest;

    internal static bool Eligible(DungeonLayout layout, int participantCount) =>
        layout.Mode.Kind == DungeonRunKind.Ordinary && layout.Purpose.Kind == DungeonRunPurposeKind.Ordinary
        && !layout.IsPractice && layout.ConsumesFatigue && layout.AncientGateVariantDungeonId is null
        && participantCount is >= 1 and <= 4 && VariantOf(layout.DungeonId) is not null;

    internal static decimal? ClearGain(DungeonRunState run) =>
        run.PartyKey.Kind == PartyKeyKind.Real && Eligible(run.Layout, run.Participants.Count)
            ? ClearGains[run.Participants.Count - 1] : null;
}
