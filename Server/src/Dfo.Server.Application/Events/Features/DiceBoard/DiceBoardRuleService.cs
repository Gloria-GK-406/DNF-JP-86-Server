using System.Collections.Immutable;
using System.Text.Json;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class DiceBoardRuleService
{
    private const int FatiguePerBonus = 30;
    private const int FatigueCap = 90;
    private const int FlowerShopPosition = 21;
    private const int DieFaces = 6;

    private static readonly ImmutableArray<DiceBoardTile> Tiles =
    [
        DiceBoardTile.Start, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary, DiceBoardTile.Gold,
        DiceBoardTile.KakunRequest, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary, DiceBoardTile.ExtraRoll,
        DiceBoardTile.Ordinary, DiceBoardTile.Gold, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary,
        DiceBoardTile.KakunRequest, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary,
        DiceBoardTile.Ordinary, DiceBoardTile.Gold, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary,
        DiceBoardTile.Ordinary, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary,
        DiceBoardTile.Ordinary, DiceBoardTile.Gold, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary,
    ];

    internal static JsonElement ConfigureParameters(JsonElement? parameters) =>
        JsonSerializer.SerializeToElement(ReadRewards(parameters), JsonSerializerOptions.Web);

    internal static JsonElement DescribeParameters(EventConfiguration configuration) => ConfigureParameters(configuration.Parameters);

    internal bool HasEarnedAllFatigueRolls(long consumed) => consumed >= FatigueCap;

    internal int Allowance(long consumed) => 2 + 2 * (int)(Math.Clamp(consumed, 0, FatigueCap) / FatiguePerBonus);

    internal DiceBoardView View(DiceBoardProgress progress, long revision, int allowance) =>
        new(progress.Position, progress.Laps, Math.Max(0, allowance - progress.UsedRolls), progress.BonusSession is not null,
            FormattableString.Invariant($"{revision}.{progress.GameDay}.{progress.Turn}"), allowance, Tiles);

    internal DateTimeOffset MailExpiresAt(DateTimeOffset now) => now.AddDays(7);

    internal (DiceBoardProgress Progress, DiceBoardRoll Result) Roll(EventConfiguration configuration,
        DiceBoardProgress progress, string session, ILotteryRandomSource random) =>
        ResolveRoll(progress, session, configuration.Parameters, (int)random.NextInt64(DieFaces) + 1,
            (int)random.NextInt64(DieFaces) + 1);

    internal static (DiceBoardProgress Progress, DiceBoardRoll Result) ResolveRoll(DiceBoardProgress progress,
        string session, JsonElement? parameters, int first, int second)
    {
        var rewards = ReadRewards(parameters);
        var distance = progress.Position + first + second;
        var completedLap = distance >= Tiles.Length;
        var landing = distance % Tiles.Length;
        var tile = Tiles[landing];
        var gold = (tile == DiceBoardTile.Gold ? rewards.TileGold : 0) + (completedLap ? rewards.LapGold : 0);
        var usingBonus = progress.BonusSession is not null;
        var additionalRoll = !usingBonus && first == second;
        var usedRolls = progress.UsedRolls + (usingBonus ? 0 : 1);
        if (tile == DiceBoardTile.ExtraRoll)
        {
            // Return a daily roll when possible. If there is nothing to refund, keep the bonus.
            if (usedRolls > 0) usedRolls--;
            else additionalRoll = true;
        }
        var next = progress with
        {
            Position = tile == DiceBoardTile.KakunRequest ? FlowerShopPosition : landing,
            Laps = progress.Laps + (completedLap ? 1 : 0),
            UsedRolls = usedRolls,
            BonusSession = additionalRoll ? session : null,
            Turn = progress.Turn + 1,
        };
        return (next, new(first, second, tile, completedLap, gold));
    }

    private static Rewards ReadRewards(JsonElement? parameters)
    {
        if (parameters is not { } value) return new(100, 1_000);
        if (value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Count() != 2
            || !TryReadGold(value, "tileGold", out var tileGold) || !TryReadGold(value, "lapGold", out var lapGold))
            throw new ArgumentException("金币格和过圈奖励均需为 0–100000 的整数。");
        return new(tileGold, lapGold);
    }

    private static bool TryReadGold(JsonElement value, string name, out int gold)
    {
        gold = 0;
        return value.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out gold) && gold is >= 0 and <= 100_000;
    }

    private sealed record Rewards(int TileGold, int LapGold);
}
