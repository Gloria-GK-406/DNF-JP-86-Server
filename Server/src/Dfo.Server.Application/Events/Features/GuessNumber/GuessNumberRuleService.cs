using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

public sealed class GuessNumberRuleService(IItemPlacementRuleService placement, IStackableActionDefinitionSource actions,
    ITownDefinitionSource towns, IDungeonDefinitionSource dungeons)
{
    internal bool CanPlay(int level) => level >= GuessNumberEvent.MinimumLevel;

    internal bool IsGuide(int npcId) => npcId == GuessNumberEvent.GuideNpcId;

    internal bool IsGuideArea(byte townId, byte areaId) =>
        townId == GuessNumberEvent.Guide.TownId && areaId == GuessNumberEvent.Guide.AreaId;

    internal async ValueTask<TownNpcPlacement?> ReadGuidePlacementAsync(byte townId, byte areaId, CancellationToken ct)
    {
        if (!IsGuideArea(townId, areaId)
            || (await towns.GetAsync(townId, ct).ConfigureAwait(false))?.AreaAt(areaId) is not { } area)
            return null;
        var npc = GuessNumberEvent.Guide;
        return (await towns.GetNpcIdsAsync(area.MapPath, ct).ConfigureAwait(false)).Contains(npc.Position.NpcId) ? null : npc;
    }

    internal JsonElement ConfigureParameters(JsonElement? submitted)
    {
        if (submitted is null) return GuessNumberEvent.Definition.InitialConfiguration.Parameters!.Value;
        if (submitted.Value.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("猜数参数须为 JSON 对象。");
        var settings = new GuessNumberSettings();
        foreach (var entry in submitted.Value.EnumerateObject())
        {
            settings = entry.Name switch
            {
                "dailyRounds" when entry.Value.ValueKind == JsonValueKind.Number && entry.Value.TryGetInt32(out var n)
                    && n is >= 1 and <= 3 => settings with { DailyRounds = n },
                "boxDropPercent" when entry.Value.ValueKind == JsonValueKind.Number && entry.Value.TryGetInt32(out var n)
                    && n is >= 0 and <= 100 => settings with { BoxDropPercent = n },
                "rewardsEnabled" when entry.Value.ValueKind is JsonValueKind.True or JsonValueKind.False
                    => settings with { RewardsEnabled = entry.Value.GetBoolean() },
                _ => throw new ArgumentException($"无效的猜数参数 {entry.Name}。"),
            };
        }
        return JsonSerializer.SerializeToElement(settings);
    }

    internal JsonElement? DescribeParameters(EventConfiguration configuration) =>
        JsonSerializer.SerializeToElement(GuessNumberSettings.Read(configuration));

    internal async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, CancellationToken ct)
    {
        try
        {
            for (var digit = -1; digit <= 9; digit++)
            {
                var itemId = GuessNumberEvent.DigitItem(digit);
                if (DigitOperand(await actions.GetAsync(itemId, ct)) is not { } operand || operand != digit
                    || await placement.PlacementForAsync(itemId, ct) is not { WorldClass: ItemWorldClass.Interchangeable })
                    return new($"猜数道具 {itemId} 缺少可用的数字动作或物品定义。");
            }
            if (!GuessNumberSettings.Read(configuration).RewardsEnabled) return new(null);
            foreach (var item in new[] { GuessNumberEvent.Win, GuessNumberEvent.Miss, GuessNumberEvent.Medal, GuessNumberEvent.Daily,
                GuessNumberEvent.Attempts, GuessNumberEvent.Wins15, GuessNumberEvent.Wins25 })
                if (await placement.PlacementForAsync(item, ct) is not { WorldClass: ItemWorldClass.Interchangeable })
                    return new($"猜数道具 {item} 缺少堆叠物品定义。");
            return new(null);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new($"读取猜数内容失败。{error.Message}");
        }
    }

    /// <summary>The stackable action of a digit item: its operands are the digit (-1 for a random one) and 1.</summary>
    internal const string DigitAction = "[guess number item]";

    private static int? DigitOperand(StackableActionDefinition? definition) =>
        definition is { IsReadable: true, Action: DigitAction, ActionOperands: [var digit and >= -1 and <= 9, 1] } ? digit : null;

    internal async ValueTask<int> ReadDigitOperandAsync(int itemId, int level, DateTimeOffset at, CancellationToken ct)
    {
        var definition = await actions.GetAsync(itemId, ct).ConfigureAwait(false);
        if (DigitOperand(definition) is not { } operand || itemId != GuessNumberEvent.DigitItem(operand))
            throw new OpeningRejectedException(OpeningRejection.WrongItem, "The source is not a guess-number digit item.");
        if (level < definition!.MinimumLevel || level > definition.MaximumLevel
            || definition.ExpiresAtUnixSeconds > 0 && at.ToUnixTimeSeconds() >= definition.ExpiresAtUnixSeconds)
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Guess-number digit item is unavailable.");
        return operand;
    }

    internal (GuessNumberState State, int Digit) AddDigit(GuessNumberState state, int operand, Func<int, int, int> draw)
    {
        var digit = SelectDigit(state.Digits, operand, draw);
        var digits = (byte[])state.Digits.Clone();
        digits[digit]++;
        return (state with { Digits = digits, Answer = state.Answer == 0 ? draw(1, 100) : state.Answer }, digit);
    }

    internal GuessNumberState ForDay(GuessNumberState? stored, long day)
    {
        var state = stored ?? GuessNumberState.Empty(day);
        return state.Day == day ? state : state with { Day = day, DailyWins = 0, DailyClaimed = false,
            Answer = 0, RoundAttempts = 0, High = 100, Low = -1 };
    }

    internal (GuessNumberState State, int Result, IReadOnlyList<ItemDeliveryGrant> Rewards)? Play(
        EventConfiguration configuration, GuessNumberState state, int action, int guess, Func<int, int, int> draw)
    {
        var settings = GuessNumberSettings.Read(configuration);
        var rewards = new List<ItemDeliveryGrant>(2);
        int result;
        if (action == 0)
        {
            if (state.DailyWins >= settings.DailyRounds || guess is < 0 or > 99 || guess <= state.Low || guess >= state.High)
                return null;
            var tens = guess / 10;
            var units = guess % 10;
            if (state.Digits[tens] < (tens == units ? 2 : 1) || state.Digits[units] == 0) return null;
            var digits = (byte[])state.Digits.Clone();
            digits[tens]--;
            digits[units]--;
            state = state with { Digits = digits };
            if (state.Answer == 0) state = state with { Answer = draw(1, 100) };
            state = state with { TotalAttempts = state.TotalAttempts + 1, RoundAttempts = state.RoundAttempts + 1 };
            if (guess == state.Answer)
            {
                result = guess;
                rewards.Add(new(GuessNumberEvent.Win, 1));
                if (state.RoundAttempts <= 7) rewards.Add(new(GuessNumberEvent.Medal, state.RoundAttempts <= 2 ? 5 : 3));
                state = state with { Answer = draw(1, 100), DailyWins = state.DailyWins + 1, TotalWins = state.TotalWins + 1,
                    RoundAttempts = 0, High = 100, Low = -1 };
            }
            else
            {
                var high = guess > state.Answer;
                result = high ? -1 : -2;
                state = high ? state with { High = guess } : state with { Low = guess };
                rewards.Add(new(GuessNumberEvent.Miss, 1));
            }
        }
        else
        {
            if (!settings.RewardsEnabled || Claim(state, action) is not { } claim) return null;
            (state, var item) = claim;
            rewards.Add(new(item, 1));
            result = 0;
        }

        return (state, result, settings.RewardsEnabled ? rewards : []);
    }

    internal bool CanDrawBox(MonsterDropContext context) =>
        context.RandomDropCount != 0 && context.MonsterRank is >= 0 and <= 3;

    internal async ValueTask<IReadOnlyList<RolledDrop>> RollBoxesAsync(MonsterDropContext context, EventConfiguration configuration,
        int level, CancellationToken ct)
    {
        var chance = GuessNumberSettings.Read(configuration).BoxDropPercent;
        if (chance == 0 || !CanPlay(level)
            || await dungeons.GetAsync(context.DungeonId, ct).ConfigureAwait(false) is not { } dungeon
            || !DungeonRecommendation.IsRecommended(dungeon, level))
            return [];

        var seed = DropRandom.SeedFor(context.Seed, context.MapId, context.Cell.X, context.Cell.Y, context.ActorSequence)
            ^ 0x4755_4553_5342_4F58UL;
        var drops = new List<RolledDrop>();
        for (var round = 0; round < context.DrawMultipliers.For(DropDrawEntry.World); round++)
        {
            var random = new DropRandom(DropRandom.ForRound(seed, new(DropDrawEntry.World, round)));
            if (random.Next(100) <= chance)
                drops.Add(new(GuessNumberEvent.DigitalBox, 1, DropRarity.Rare, DropItemKind.Stackable));
        }
        return drops;
    }

    private static int SelectDigit(byte[] digits, int operand, Func<int, int, int> draw)
    {
        if (operand >= 0 && digits[operand] < byte.MaxValue) return operand;
        if (operand == -1)
        {
            var available = Enumerable.Range(0, digits.Length).Where(index => digits[index] < byte.MaxValue).ToArray();
            if (available.Length > 0) return available[draw(0, available.Length)];
        }
        throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Guess-number digit is at capacity.");
    }

    private static (GuessNumberState State, int Item)? Claim(GuessNumberState state, int action) => action switch
    {
        1 when state.DailyWins > 0 && !state.DailyClaimed => (state with { DailyClaimed = true }, GuessNumberEvent.Daily),
        2 when state.TotalAttempts >= 99 && (state.Milestones & 1) == 0 =>
            (state with { Milestones = (byte)(state.Milestones | 1) }, GuessNumberEvent.Attempts),
        3 when state.TotalWins >= 15 && (state.Milestones & 2) == 0 =>
            (state with { Milestones = (byte)(state.Milestones | 2) }, GuessNumberEvent.Wins15),
        4 when state.TotalWins >= 25 && (state.Milestones & 4) == 0 =>
            (state with { Milestones = (byte)(state.Milestones | 4) }, GuessNumberEvent.Wins25),
        _ => null,
    };
}

internal sealed record GuessNumberSettings(
    [property: System.Text.Json.Serialization.JsonPropertyName("dailyRounds")] int DailyRounds = 3,
    [property: System.Text.Json.Serialization.JsonPropertyName("boxDropPercent")] int BoxDropPercent = 5,
    [property: System.Text.Json.Serialization.JsonPropertyName("rewardsEnabled")] bool RewardsEnabled = true)
{
    internal static GuessNumberSettings Read(EventConfiguration configuration) =>
        configuration.Parameters?.Deserialize<GuessNumberSettings>() ?? new();
}
