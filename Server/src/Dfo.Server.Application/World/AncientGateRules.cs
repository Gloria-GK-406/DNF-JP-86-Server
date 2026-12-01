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

    internal static AncientGateEntryPlan? PlanFor(int dungeonId)
    {
        if (VariantOf(dungeonId) is not { } variantDungeonId)
            return null;
        var variant = variantDungeonId - 5040;
        var soul = variant >= 7;
        return new(variantDungeonId, 55809 + 2 * (variant % 7) + (soul ? 1 : 0), soul ? 59275 : 59272);
    }

    internal static bool Eligible(DungeonLayout layout, int participantCount) =>
        layout.Mode.Kind == DungeonRunKind.Ordinary && layout.Purpose.Kind == DungeonRunPurposeKind.Ordinary
        && !layout.IsPractice && layout.ConsumesFatigue
        && participantCount is >= 1 and <= 4;

    internal static decimal? ClearGain(DungeonLayout layout, PartyKeyKind partyKind, int participantCount) =>
        partyKind == PartyKeyKind.Real && Eligible(layout, participantCount) && VariantOf(layout.DungeonId) is not null
            ? ClearGains[participantCount - 1] : null;
}
