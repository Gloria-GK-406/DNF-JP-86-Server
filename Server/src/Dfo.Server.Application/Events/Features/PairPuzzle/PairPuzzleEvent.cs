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
        services.AddScoped<PairPuzzleDailyRefresh>();
        services.AddScheduledTaskFactory(sp => new(PairPuzzleDailyRefresh.TaskId,
            new DailyResetTaskSchedule(sp.GetRequiredService<IDailyResetRuleService>()), typeof(PairPuzzleDailyRefresh)));
    }
}

internal sealed class PairPuzzleRuleService(IPairPuzzleDefinitionSource source, IItemPlacementRuleService items,
    IDungeonDefinitionSource dungeons)
{
    internal const int DailyLimit = 20;
    internal const int PointsPerPair = 10;
    internal const int Side = 4;

    internal async ValueTask<(PairPuzzleDefinition? Definition, string? Error)> ReadAsync(EventConfiguration configuration,
        CancellationToken ct)
    {
        try
        {
            var definition = await source.ReadAsync(ct).ConfigureAwait(false);
            if (definition.MinimumLevel <= 0 || definition.MaximumLevel < definition.MinimumLevel
                || definition.DailyFreeChances is < 0 or > DailyLimit || definition.Boards.Length == 0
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
