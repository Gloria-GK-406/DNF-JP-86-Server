using System.Text.Json;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed record SeriaCommissionStart(DateTimeOffset Deadline, int WelcomeItemId, int CompletionItemId);

internal sealed class SeriaCommissionRuleService(IItemPlacementRuleService items, IDailyResetRuleService reset)
{
    private const int DefaultDrawProbabilityPercent = 5;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    private static readonly Parameters Defaults = new(86400, 1, 7833, 7834);

    internal byte ClearTarget => 3;

    internal static JsonElement ConfigureParameters(JsonElement? submitted) =>
        JsonSerializer.SerializeToElement(Read(submitted), Json);

    internal DateOnly GameDay(DateTimeOffset now) => reset.PeriodDay(now);

    internal bool MeetsMinimumLevel(EventConfiguration configuration, int level) =>
        level >= Read(configuration.Parameters).MinimumLevel;

    internal SeriaCommissionStart? Draw(EventConfiguration configuration, DateTimeOffset now, ILotteryRandomSource random)
    {
        var rules = Read(configuration.Parameters);
        if (random.NextInt64(100) >= rules.DrawProbabilityPercent) return null;

        var personalEnd = now.AddSeconds(rules.DurationSeconds);
        var deadline = configuration.EndsAt is { } seasonEnd && seasonEnd < personalEnd ? seasonEnd : personalEnd;
        return new(deadline, rules.WelcomeItemId, rules.CompletionItemId);
    }

    internal bool CountsRun(DungeonRunState run) =>
        run is { ClearOpen: true, Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary } };

    internal async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, CancellationToken ct)
    {
        var rules = Read(configuration.Parameters);
        foreach (var itemId in new[] { rules.WelcomeItemId, rules.CompletionItemId })
        {
            var placement = await items.PlacementForAsync(itemId, ct).ConfigureAwait(false);
            if (placement is not { WorldClass: ItemWorldClass.Interchangeable }
                || placement.Destination.Space is BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot)
                return new($"委托附件 {itemId} 必须是可投递的堆叠物品。");
        }
        return new(null);
    }

    private static Parameters Read(JsonElement? submitted)
    {
        if (submitted is null) return Defaults;

        Parameters? rules;
        try { rules = submitted.Value.Deserialize<Parameters>(Json); }
        catch (JsonException error) { throw new ArgumentException("委托参数格式无效。", error); }

        return rules is { DurationSeconds: >= 10 and <= 86400, MinimumLevel: >= 1 and <= 86,
            WelcomeItemId: > 0, CompletionItemId: > 0, DrawProbabilityPercent: >= 0 and <= 100 }
            ? rules : throw new ArgumentException("委托需要 10 至 86400 秒、1 至 86 级、0 至 100 的整数抽中百分比与两个有效的附件 ID。");
    }

    private sealed record Parameters(int DurationSeconds, int MinimumLevel, int WelcomeItemId, int CompletionItemId,
        int DrawProbabilityPercent = DefaultDrawProbabilityPercent);
}
