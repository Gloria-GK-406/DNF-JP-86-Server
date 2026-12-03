using System.Globalization;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Application.Scheduling;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal sealed record OnTimeRewardOptions(int Gold, int ItemId, int ItemCount);

internal static class OnTimeRewardRegistration
{
    internal const string TaskId = "event.on-time-reward";

    internal static IServiceCollection AddOnTimeReward(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("OnTimeReward");
        if (!settings.GetValue<bool>("Enabled")) return services;

        var time = settings["Time"] ?? "16:00:00";
        if (!TimeOnly.TryParseExact(time, ["HH:mm", "HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
            throw new ArgumentException("OnTimeReward:Time requires HH:mm or HH:mm:ss.");
        var minutes = settings.GetValue("UtcOffsetMinutes", 540);
        if (minutes is < -840 or > 840)
            throw new ArgumentOutOfRangeException("OnTimeReward:UtcOffsetMinutes", "The UTC offset must be between -840 and 840 minutes.");

        var gold = settings.GetValue("Gold", 10_000);
        var item = settings.GetValue<int>("ItemId");
        var count = settings.GetValue<int>("ItemCount");
        if (gold < 0 || item < 0 || count < 0 || (item == 0) != (count == 0) || gold == 0 && item == 0)
            throw new ArgumentException("OnTimeReward requires positive Gold or both a positive ItemId and ItemCount.");

        services.AddSingleton(new OnTimeRewardOptions(gold, item, count));
        services.AddScoped<OnTimeRewardTask>();
        services.AddScoped<OnTimeRewardDomainService>();
        return services.AddScheduledTask(new(TaskId, new DailyTaskSchedule(at, TimeSpan.FromMinutes(minutes)), typeof(OnTimeRewardTask)));
    }
}
