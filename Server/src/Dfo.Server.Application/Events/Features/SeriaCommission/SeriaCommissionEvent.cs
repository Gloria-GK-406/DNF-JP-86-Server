using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal sealed record SeriaCommissionRules(int DurationSeconds, int MinimumLevel, int WelcomeItemId, int CompletionItemId,
    int DrawProbabilityPercent = SeriaCommissionEvent.DefaultDrawProbabilityPercent);

internal sealed class SeriaCommissionEvent(IItemPlacementRuleService items)
    : IManagedEventDeclaration, IManagedEventParameters, IManagedEventActivationCheck
{
    internal const int DefaultDrawProbabilityPercent = 5;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    private static readonly SeriaCommissionRules DefaultRules = new(86400, 1, 7833, 7834);

    public static ManagedEventDefinition Definition { get; } = new(537, "seria-commission",
        new(0, "initial", false, "赛丽亚特殊委托", "赛丽亚委托", "", "", "", null, null)
        {
            Parameters = JsonSerializer.SerializeToElement(DefaultRules, Json),
        }, SupportsNewSeason: true);

    internal static SeriaCommissionRules Rules(EventConfiguration configuration) => Read(configuration.Parameters);

    public JsonElement ConfigureParameters(JsonElement? submitted) => JsonSerializer.SerializeToElement(Read(submitted), Json);

    public JsonElement? DescribeParameters(EventConfiguration configuration) => configuration.Parameters;

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        var rules = Rules(configuration);
        foreach (var itemId in new[] { rules.WelcomeItemId, rules.CompletionItemId })
        {
            var placement = await items.PlacementForAsync(itemId, ct).ConfigureAwait(false);
            if (placement is not { WorldClass: ItemWorldClass.Interchangeable }
                || placement.Destination.Space is BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot)
                return new($"委托附件 {itemId} 必须是可投递的堆叠物品。");
        }
        return new(null);
    }

    private static SeriaCommissionRules Read(JsonElement? submitted)
    {
        if (submitted is null) return DefaultRules;

        SeriaCommissionRules? rules;
        try { rules = submitted.Value.Deserialize<SeriaCommissionRules>(Json); }
        catch (JsonException error) { throw new ArgumentException("委托参数格式无效。", error); }

        return rules is { DurationSeconds: >= 10 and <= 86400, MinimumLevel: >= 1 and <= 86,
            WelcomeItemId: > 0, CompletionItemId: > 0, DrawProbabilityPercent: >= 0 and <= 100 }
            ? rules : throw new ArgumentException("委托需要 10 至 86400 秒、1 至 86 级、0 至 100 的整数抽中百分比与两个有效的附件 ID。");
    }
}

internal static class SeriaCommissionRegistration
{
    internal static IServiceCollection AddSeriaCommission(this IServiceCollection services)
    {
        services.AddManagedEvent<SeriaCommissionEvent>();
        services.TryAddSingleton<ISeriaCommissionDomainService, SeriaCommissionDomainService>();
        return services;
    }
}
