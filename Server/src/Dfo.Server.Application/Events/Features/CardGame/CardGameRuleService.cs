using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.World;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class CardGameRuleService(ICardGameDefinitionSource content, ILotteryRandomSource random,
    ITownDefinitionSource townContent)
{
    private const int AttemptsPerDifficulty = 5;
    private const int DifficultyCount = 5;
    private const int DeckSize = 5;
    private const int WinsToFinish = 3;
    private const int RateScale = 10_000;
    private const byte RewardAvailable = 1;
    private static readonly TimeSpan MatchLifetime = TimeSpan.FromMinutes(30);
    private readonly Lazy<CardGameDefinition> definition = new(content.Read);
    private CardGameDefinition Definition => definition.Value;

    internal void EnsureContentLoaded() => _ = Definition;

    internal bool IsActivityCard(int itemId) => Definition.Cards.ContainsKey(itemId);

    internal async ValueTask<bool> NativeCampHasNpcAsync(byte townId, byte areaId, CancellationToken ct)
    {
        if (!ThreeKingdomsDungeonRuleService.IsCamp(townId, areaId))
            return false;

        var town = await townContent.GetAsync(townId, ct);
        return town?.AreaAt(areaId) is { } camp
            && (await townContent.GetNpcIdsAsync(camp.MapPath, ct)).Contains(CardGameEntrance.NativeNpcId);
    }

    internal CardGameProgress ProgressForDay(CardGameProgress? progress, DateOnly day)
    {
        if (progress is null) return CardGameProgress.Empty(day);
        if (progress.Day == day) return progress;

        var dailyMask = Definition.Rewards.Select((reward, index) =>
                reward.Kind is CardGameRewardKind.Compound or CardGameRewardKind.DailyWin or CardGameRewardKind.Attendance
                    ? 1 << index : 0)
            .Aggregate(0, (mask, bit) => mask | bit);
        return progress with
        {
            Day = day, Attempts = new int[DifficultyCount], DailyWins = 0, Compounds = 0, CompletedGames = 0,
            Claimed = progress.Claimed & ~dailyMask, Match = null,
        };
    }

    internal CardGameStatus Status(CardGameProgress progress) =>
        new(progress, Definition.Rewards.Select((reward, index) => RewardStatus(progress, reward, index)).ToArray());

    internal static CardGameMatch? ActiveMatch(CardGameMatch? match, SelectedSessionIdentity session,
        long visitId, long eventRevision, DateTimeOffset at) =>
        match is not null && match.Connection == session.ConnectionId.Value && match.Generation == session.ConnectionGeneration
        && match.Visit == visitId && match.EventRevision == eventRevision && at - match.StartedAt < MatchLifetime
            ? match : null;

    internal bool CanStart(CardGameProgress progress, CardGameMatch? match, int difficulty, int[] cards) =>
        match is null && (uint)difficulty < (uint)progress.Attempts.Length
        && progress.Attempts[difficulty] < AttemptsPerDifficulty
        && cards.Length == DeckSize && cards.Distinct().Count() == DeckSize && cards.All(IsActivityCard);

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

    internal (CardGameProgress Progress, CardGameTurn Turn)? PlayRound(CardGameProgress progress, CardGameMatch match, int cardId)
    {
        var index = Array.IndexOf(match.Player, cardId);
        if (index < 0 || (match.UsedCards & (1 << index)) != 0 || !Definition.Cards.TryGetValue(cardId, out var player))
            return null;

        var enemy = Definition.Cards[match.Opponent[match.Rounds]];
        var won = (player.Type, enemy.Type) switch
        {
            (0, 10) => true, // Diao Chan defeats Lu Bu across all card grades.
            (10, 0) => false,
            _ => player.Power >= enemy.Power,
        };
        var wins = match.Wins + (won ? 1 : 0);
        var rounds = match.Rounds + 1;
        var result = wins >= WinsToFinish ? 1 : rounds - wins >= WinsToFinish ? 2 : 0;
        var remaining = match.Player.Select((id, slot) => (match.UsedCards & (1 << slot)) != 0 ? 0 : id).ToArray();
        var turn = new CardGameTurn(CardGameAction.Play, remaining, match.Opponent, won ? 1 : 2, result, index, enemy.ItemId, match.Rounds);
        var next = progress with
        {
            Match = result == 0 ? match with { Rounds = rounds, Wins = wins, UsedCards = match.UsedCards | (1 << index) } : null,
            SpecialWins = progress.SpecialWins + (player.Type == 0 && enemy.Type == 10 ? 1 : 0),
            CompletedGames = progress.CompletedGames + (result != 0 ? 1 : 0),
            DailyWins = progress.DailyWins + (result == 1 ? 1 : 0),
        };
        if (result == 1)
        {
            next = next with { WinsByDifficulty = (int[])progress.WinsByDifficulty.Clone() };
            next.WinsByDifficulty[match.Difficulty]++;
        }
        return (next, turn);
    }

    internal (CardGameProgress Progress, ItemDeliveryGrant Grant)? ClaimReward(CardGameProgress progress, int index)
    {
        if ((uint)index >= (uint)Definition.Rewards.Length)
            return null;
        var reward = Definition.Rewards[index];
        if (RewardStatus(progress, reward, index) != RewardAvailable)
            return null;
        return (progress with { Claimed = progress.Claimed | (1 << index) }, new(reward.ItemId, reward.Count));
    }

    private static byte RewardStatus(CardGameProgress progress, CardGameReward reward, int index)
    {
        if ((progress.Claimed & (1 << index)) != 0) return 2;
        var count = reward.Kind switch
        {
            CardGameRewardKind.Compound => progress.Compounds,
            CardGameRewardKind.DailyWin => progress.DailyWins,
            CardGameRewardKind.Attendance => progress.CompletedGames,
            CardGameRewardKind.DifficultyWin => progress.WinsByDifficulty[reward.Difficulty],
            CardGameRewardKind.Special => progress.SpecialWins,
            _ => throw new ArgumentOutOfRangeException(nameof(reward)),
        };
        return count >= reward.Target ? RewardAvailable : (byte)0;
    }

    internal (int ItemId, bool Upgraded) Compound(int firstId, int secondId)
    {
        // The historical client accepted mixed grades. Choosing the lower source row is a JP86 rule.
        var grade = Math.Min(Definition.Cards[firstId].Grade, Definition.Cards[secondId].Grade);
        var upgraded = random.NextInt64(RateScale) < Definition.UpgradeWeights[grade];
        if (upgraded) grade++;
        var pool = Definition.Cards.Values.Where(c => c.Grade == grade).OrderBy(c => c.ItemId).ToArray();
        return (pool[(int)random.NextInt64(pool.Length)].ItemId, upgraded);
    }
}
