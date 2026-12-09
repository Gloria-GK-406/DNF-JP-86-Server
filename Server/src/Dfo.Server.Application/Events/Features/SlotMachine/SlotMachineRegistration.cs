using System.Globalization;
using Dfo.Server.Abstractions.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class SlotMachineRegistration
{
    internal static void AddSlotMachine(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("SlotMachine");
        var defaults = SlotMachineRules.Defaults();
        var symbols = section.GetSection("Symbols").GetChildren().ToArray();
        services.TryAddSingleton(new SlotMachineRules(
            Read(section["WeekdayRounds"], defaults.WeekdayRounds),
            Read(section["WeekendRounds"], defaults.WeekendRounds),
            Read(section["FallbackItemId"], defaults.FallbackItemId),
            Read(section["FallbackCount"], defaults.FallbackCount),
            symbols.Length == 0 ? defaults.Reels
                : symbols.Select(row => new SlotMachineSymbol(Read(row["ItemId"], 0), Read(row["Count"], 0), Read(row["Weight"], 0))).ToArray(),
            Read(section["DailyCap"], defaults.DailyCap), Read(section["MissWeight"], defaults.MissWeight)));
        services.AddManagedEvent<SlotMachineEvent>();
        services.TryAddSingleton<SlotMachineTownNpcRuleService>();
        services.TryAddSingleton<ISlotMachineDomainService, SlotMachineDomainService>();
    }

    private static int Read(string? value, int fallback) => value is null
        ? fallback : int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
}
