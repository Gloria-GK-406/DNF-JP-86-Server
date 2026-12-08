using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal sealed class AdventurerTrainingEvent(AdventurerTrainingRules rules, IItemPlacementRuleService items)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventInfoContribution
{
    // Local calendar entry. Native event 284 has a separate client flow.
    public static ManagedEventDefinition Definition { get; } = new(60502, "adventurer-training",
        new(0, "initial", false, "冒险家养成", "冒险家养成", "在城镇区域聊天输入 !raise，开始养成与海底采集。",
            "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        if (!rules.IsValid) return new("冒险家养成参数超出允许范围。");
        if (rules.CompletionItemId != 0
            && (await items.PlacementForAsync(rules.CompletionItemId, ct).ConfigureAwait(false) is not { } item
                || item.WorldClass != ItemWorldClass.Interchangeable))
            return new("冒险家养成奖励需要可堆叠的道具模板。");
        return new(null);
    }
}

internal sealed record AdventurerTrainingRules(int TownId, int MinimumLevel, int DailyPoints, int DailyCoins,
    int CompletionGold, int RoundSeconds, int CompletionItemId, int CompletionItemCount)
{
    internal bool IsValid => TownId is >= 0 and < 255 && MinimumLevel is >= 1 and <= 86
        && DailyPoints is >= 5 and <= 100 && DailyCoins is >= 2 and <= 50
        && CompletionGold is >= 0 and <= 100_000 && RoundSeconds is >= 30 and <= 300
        && CompletionItemId >= 0 && CompletionItemCount is >= 1 and <= 99;
}

internal sealed class AdventurerTrainingTownNpcRuleService(AdventurerTrainingRules rules, IEntryPlacementRuleService rooms)
{
    internal async ValueTask<TownNpcPlacement?> ReadPlacementAsync(byte townId, byte areaId, CancellationToken ct) =>
        (rules.TownId == 0 || townId == rules.TownId) && await rooms.IsSeriaRoomAsync(townId, areaId, ct).ConfigureAwait(false)
            ? new TownNpcPlacement(townId, areaId, new(600, 300) { NpcId = 3093 }, FacesLeft: true)
            : null;
}

internal static class AdventurerTrainingRegistration
{
    internal static IServiceCollection AddAdventurerTraining(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("AdventurerTraining");
        services.TryAddSingleton(new AdventurerTrainingRules(section.GetValue("TownId", 0),
            section.GetValue("MinimumLevel", 17), section.GetValue("DailyPoints", 24),
            section.GetValue("DailyCoins", 6), section.GetValue("CompletionGold", 10_000),
            section.GetValue("RoundSeconds", 120), section.GetValue("CompletionItemId", 0),
            section.GetValue("CompletionItemCount", 1)));
        services.AddManagedEvent<AdventurerTrainingEvent>();
        services.TryAddSingleton<AdventurerTrainingTownNpcRuleService>();
        services.TryAddSingleton<IAdventurerTrainingDomainService, AdventurerTrainingDomainService>();
        return services;
    }
}
