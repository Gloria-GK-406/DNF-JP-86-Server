using System.Text.Json;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal sealed class PairPuzzleEvent(PairPuzzleRuleService rules, IPairPuzzlePersistence progress)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck, IManagedEventConfigurationConstraint
{
    public static ManagedEventDefinition Definition { get; } = new(2200, "pair-puzzle",
        new(0, "initial", false, "翻牌配对", "翻牌配对", "通关适正地下城获得翻牌机会。", "", "", null, null),
        SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        var (definition, error) = await rules.ReadAsync(configuration, ct).ConfigureAwait(false);
        return definition is null ? new(error) : new(null, prepareState ? JsonSerializer.SerializeToElement(definition) : null);
    }

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt,
        DateTimeOffset endsAt, CancellationToken ct)
    {
        if (current.StartsAt != startsAt && await progress.HasProgressAsync(current.SeasonId, ct).ConfigureAwait(false))
            throw new ArgumentException("已有翻牌进度的期次不能改变开始时间，请创建新期次。");
    }

    internal static void Register(IServiceCollection services)
    {
        services.AddManagedEvent<PairPuzzleEvent>();
        services.AddSingleton<PairPuzzleRuleService>();
        services.AddSingleton<IPairPuzzleDomainService, PairPuzzleDomainService>();
        services.AddManagedEventClearProgress<PairPuzzleEvent, PairPuzzleClearSubscriber>();
        services.AddScoped<PairPuzzleDailyRefresh>();
        services.AddScheduledTaskFactory(sp => new(PairPuzzleDailyRefresh.TaskId,
            new DailyResetTaskSchedule(sp.GetRequiredService<IDailyResetRuleService>()), typeof(PairPuzzleDailyRefresh)));
    }
}

internal sealed class PairPuzzleRuleService(IPairPuzzleDefinitionSource source, IItemPlacementRuleService items,
    IDungeonDefinitionSource dungeons)
{
    private const int LoginChances = 5;
    private const int PointsPerPair = 10;
    private const int Side = 4;
    // A21 uses each face ID as an index into card.img. Frame zero cannot represent a playable face.
    private const byte LastCardFace = 8;

    // The managed event has already validated the content against the frozen definition.
    internal ValueTask<PairPuzzleDefinition> ReadOpenDefinitionAsync(EventConfiguration configuration, CancellationToken ct) =>
        configuration.State is { } frozen
            ? ValueTask.FromResult(frozen.Deserialize<PairPuzzleDefinition>()
                ?? throw new InvalidDataException("The frozen pair puzzle definition is missing."))
            : ReadPlayableDefinitionAsync(ct);

    private async ValueTask<PairPuzzleDefinition> ReadPlayableDefinitionAsync(CancellationToken ct)
    {
        var definition = await source.ReadAsync(ct).ConfigureAwait(false);
        var boards = definition.Boards.Where(board => board.Cards.All(face => face is > 0 and <= LastCardFace)).ToArray();
        if (boards.Length == 0)
            throw new InvalidDataException("No pair puzzle boards have all card faces in the bundled A21 card.img.");
        return definition with { Boards = boards };
    }

    internal static PairPuzzleProgress? ApplyLogin(PairPuzzleProgress progress) => progress.LoginClaimed ? null : progress with
    {
        Granted = checked(progress.Granted + LoginChances),
        LoginClaimed = true,
    };

    internal static PairPuzzleProgress ApplyClear(PairPuzzleProgress progress) =>
        progress with { Granted = checked(progress.Granted + 1) };

    internal static (PairPuzzleProgress Progress, bool Matched)? Choose(PairPuzzleBoard board, PairPuzzleProgress progress,
        PairPuzzleSelection selection)
    {
        if (selection.FirstRow >= Side || selection.FirstColumn >= Side || selection.SecondRow >= Side
            || selection.SecondColumn >= Side || progress.Used >= progress.Granted) return null;

        var first = selection.FirstRow * Side + selection.FirstColumn;
        var second = selection.SecondRow * Side + selection.SecondColumn;
        var selected = (1 << first) | (1 << second);
        if (first == second || (progress.Matched & selected) != 0) return null;

        var next = progress with { Used = progress.Used + 1 };
        if (board.Cards[first] != board.Cards[second]) return (next, false);
        return (next with
        {
            Points = (ushort)Math.Min(ushort.MaxValue, progress.Points + PointsPerPair),
            Matched = (ushort)(progress.Matched | selected),
        }, true);
    }

    internal static (PairPuzzleProgress Progress, ItemDeliveryGrant Grant)? Redeem(PairPuzzleDefinition definition,
        PairPuzzleProgress progress, ushort points)
    {
        var reward = definition.Rewards.SingleOrDefault(reward => reward.Points == points);
        return reward is null || progress.Points < points ? null
            : (progress with { Points = (ushort)(progress.Points - points) }, new ItemDeliveryGrant(reward.ItemId, 1));
    }

    internal static (PairPuzzleBoard Board, PairPuzzleProgress Progress) ForDay(PairPuzzleDefinition definition,
        DateTimeOffset firstDay, DateTimeOffset period, PairPuzzleProgress? saved)
    {
        var day = period.ToUnixTimeSeconds();
        var board = definition.Boards[(period - firstDay).Days % definition.Boards.Length];
        return (board, saved?.Day == day ? saved : new(day, definition.DailyFreeChances, 0, saved?.Points ?? 0, 0));
    }

    internal static PairPuzzleState Project(PairPuzzleBoard board, PairPuzzleProgress progress) => new(board.Id,
        [.. board.Cards.Where((_, index) => (progress.Matched & (1 << index)) != 0).Distinct().Order()],
        (ushort)Math.Min(ushort.MaxValue, progress.Granted - progress.Used), progress.Points);

    internal async ValueTask<(PairPuzzleDefinition? Definition, string? Error)> ReadAsync(EventConfiguration configuration,
        CancellationToken ct)
    {
        try
        {
            var definition = await ReadPlayableDefinitionAsync(ct).ConfigureAwait(false);
            if (definition.MinimumLevel <= 0 || definition.MaximumLevel < definition.MinimumLevel
                || definition.DailyFreeChances < 0
                || definition.Boards.Select(board => board.Id).Distinct().Count() != definition.Boards.Length
                || definition.Boards.Any(board => board.Id == 0 || board.Cards.Length != Side * Side
                    || board.Cards.GroupBy(card => card).Any(pair => pair.Key == 0 || pair.Count() != 2))
                || definition.Rewards.Length == 0
                || definition.Rewards.Select(reward => reward.Points).Distinct().Count() != definition.Rewards.Length)
                return (null, "翻牌活动的盘面或奖励表无效。");

            foreach (var reward in definition.Rewards)
                if (reward.Points == 0 || reward.ItemId <= 0
                    || await items.PlacementForAsync(reward.ItemId, ct).ConfigureAwait(false) is not { WorldClass: ItemWorldClass.Interchangeable })
                    return (null, $"翻牌奖励 {reward.ItemId} 无法作为堆叠物品投递。");

            if (configuration.State is { } frozen && frozen.GetRawText() != JsonSerializer.Serialize(definition))
                return (null, "本期次的翻牌 PVF 已改变，请恢复原配置或创建新期次。");
            return (definition, null);
        }
        catch (Exception error) when (error is InvalidDataException or InvalidOperationException or IOException or OverflowException or ArgumentException)
        {
            return (null, error.Message);
        }
    }

    internal async ValueTask<bool> RecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    internal static bool Eligible(PairPuzzleDefinition definition, int level) =>
        level >= definition.MinimumLevel && level <= definition.MaximumLevel;
}
