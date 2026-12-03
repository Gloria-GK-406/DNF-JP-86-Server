using System.Security.Cryptography;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Application.Events;

internal static class AdventurerTrainingDive
{
    internal const int Steps = 4;
    private const int MaximumAir = 2;

    internal static AdventurerTrainingRound Start(DateTimeOffset expiresAt) =>
        NextScene(new(1, 0, MaximumAir, 0, 0, expiresAt));

    internal static AdventurerTrainingRound Swim(AdventurerTrainingRound round, int lane)
    {
        var (score, air) = lane == round.FishLane ? (1, Math.Min(MaximumAir, round.Air + 1))
            : lane == round.PearlLane && round.Air > 0 ? (3, round.Air - 1)
            : (0, Math.Max(0, round.Air - 1));
        var next = round with { Step = round.Step + 1, Score = round.Score + score, Air = air };
        return next.Step <= Steps ? NextScene(next) : next;
    }

    internal static string Prompt(int number, AdventurerTrainingRound round)
    {
        var reef = 6 - round.FishLane - round.PearlLane;
        return $"海底采集 {number}-{round.Step}，气量 {round.Air}，得分 {round.Score}。"
            + $"鱼群在 {round.FishLane}，珍珠在 {round.PearlLane}，礁石在 {reef}。"
            + $"输入 !raise swim {number} {round.Step} 1/2/3。";
    }

    private static AdventurerTrainingRound NextScene(AdventurerTrainingRound round)
    {
        var pearl = RandomNumberGenerator.GetInt32(1, 4);
        var fish = (pearl - 1 + RandomNumberGenerator.GetInt32(1, 3)) % 3 + 1;
        return round with { PearlLane = pearl, FishLane = fish };
    }
}
