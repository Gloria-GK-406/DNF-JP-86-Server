using System.Globalization;
using Dfo.Server.Abstractions.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class LuckyPickRegistration
{
    internal static void AddLuckyPick(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("LuckyPick");
        var defaults = LuckyPickRules.Defaults();
        var prizes = section.GetSection("Prizes").GetChildren().ToArray();
        var rules = new LuckyPickRules(Read(section["DailyDraws"], defaults.DailyDraws),
            Read(section["GuaranteedDraw"], defaults.GuaranteedDraw),
            prizes.Length == 0 ? defaults.Prizes
                : prizes.Select(p => new LuckyPickPrize(Read(p["ItemId"], 0), Read(p["Count"], 0), Read(p["Weight"], 0))).ToArray())
        {
            EarnedChances = section.GetValue("EarnedChances", defaults.EarnedChances),
        };
        services.TryAddSingleton(rules);
        services.AddManagedEvent<LuckyPickEvent>();
        services.TryAddSingleton<LuckyPickRuleService>();
        services.TryAddSingleton<LuckyPickTownNpcRuleService>();
        services.TryAddSingleton<ILuckyPickDomainService, LuckyPickDomainService>();
    }

    private static int Read(string? value, int fallback) => value is null
        ? fallback : int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
}
