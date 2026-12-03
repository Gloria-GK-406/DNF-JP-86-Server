using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class CardGameRules(ICardGameDefinitionSource content, ILotteryRandomSource random)
{
    public const int AttemptsPerDifficulty = 5;
    public const int DeckSize = 5;
    private const int RateScale = 10_000;
    private readonly Lazy<CardGameDefinition> definition = new(content.Read);
    internal CardGameDefinition Definition => definition.Value;

    internal int DailyRewards => Definition.Rewards.Select((reward, index) => reward.Daily ? 1 << index : 0)
        .Aggregate(0, (mask, bit) => mask | bit);

    internal CardGameStatus Status(CardGameProgress progress) =>
        new(progress, Definition.Rewards.Select(progress.RewardStatus).ToArray());

    internal int[] Deal(int difficulty)
    {
        var chosen = new List<int>(DeckSize);
        foreach (var grade in Definition.OpponentGrades[difficulty])
        {
            var pool = Definition.Cards.Values.Where(c => c.Grade == grade && !chosen.Contains(c.ItemId))
                .OrderBy(c => c.ItemId).ToArray();
            chosen.Add(pool[(int)random.NextInt64(pool.Length)].ItemId);
        }

        for (var i = chosen.Count - 1; i > 0; i--)
        {
            var j = (int)random.NextInt64(i + 1);
            (chosen[i], chosen[j]) = (chosen[j], chosen[i]);
        }
        return [.. chosen];
    }

    internal static bool Wins(EventPlayingCard player, EventPlayingCard opponent) => (player.Type, opponent.Type) switch
    {
        (0, 10) => true, // Diao Chan defeats Lu Bu across all card grades.
        (10, 0) => false,
        _ => player.Power >= opponent.Power,
    };

    internal EventPlayingCard Compound(EventPlayingCard first, EventPlayingCard second)
    {
        // The historical client accepted mixed grades. Choosing the lower source row is a JP86 rule.
        var grade = Math.Min(first.Grade, second.Grade);
        if (random.NextInt64(RateScale) < Definition.UpgradeWeights[grade]) grade++;
        var pool = Definition.Cards.Values.Where(c => c.Grade == grade).OrderBy(c => c.ItemId).ToArray();
        return pool[(int)random.NextInt64(pool.Length)];
    }
}
