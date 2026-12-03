using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal sealed class AdventurerTrainingEvent(AdventurerTrainingRules rules)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventInfoContribution
{
    // Local calendar entry. Native event 284 has a separate client flow.
    public static ManagedEventDefinition Definition { get; } = new(60502, "adventurer-training",
        new(0, "initial", false, "冒险家养成", "冒险家养成", "在城镇区域聊天输入 !raise，开始养成与海底采集。",
            "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) =>
        ValueTask.FromResult(new ManagedEventAvailability(rules.IsValid ? null : "冒险家养成参数超出允许范围。"));
}

internal sealed record AdventurerTrainingRules(int TownId, int MinimumLevel, int DailyPoints, int DailyCoins,
    int CompletionGold, int RoundSeconds)
{
    internal bool IsValid => TownId is >= 0 and < 255 && MinimumLevel is >= 1 and <= 86
        && DailyPoints is >= 5 and <= 100 && DailyCoins is >= 2 and <= 50
        && CompletionGold is >= 0 and <= 100_000 && RoundSeconds is >= 30 and <= 300;
}

internal static class AdventurerTrainingRegistration
{
    internal static IServiceCollection AddAdventurerTraining(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("AdventurerTraining");
        services.TryAddSingleton(new AdventurerTrainingRules(section.GetValue("TownId", 0),
            section.GetValue("MinimumLevel", 17), section.GetValue("DailyPoints", 24),
            section.GetValue("DailyCoins", 6), section.GetValue("CompletionGold", 10_000),
            section.GetValue("RoundSeconds", 120)));
        services.AddManagedEvent<AdventurerTrainingEvent>();
        services.TryAddSingleton<IAdventurerTrainingDomainService, AdventurerTrainingDomainService>();
        return services;
    }
}
