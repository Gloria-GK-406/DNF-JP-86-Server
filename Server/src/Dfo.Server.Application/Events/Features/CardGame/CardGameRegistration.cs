using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal sealed class CardGameEvent(CardGameRuleService rules, CardGameEntrance entrance)
    : CardGameEventAvailability(rules), IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventDynamicSurface
{
    // One native NPC serves both the match and the compound event.
    public static ManagedEventDefinition Definition { get; } = new(2311, "card-game",
        new(0, "initial", false, "三国英豪卡牌对局", "卡牌对局", "", "", "", null, null), SupportsNewSeason: true)
    {
        TownNpcsAwaitConfiguration = true,
        TownNpcsOpenWith = [CardGameCompoundEvent.Definition.EventId],
    };

    public ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyList<TownNpcPlacement>>(entrance.Town == townId && entrance.Area == areaId
            ? [new(townId, areaId, new(entrance.X, entrance.Y) { NpcId = CardGameEntrance.NativeNpcId }, FacesLeft: false)]
            : []);

    public EventInfo[] ProjectInfo(EventConfiguration config) =>
        [Definition.DetailedInfo(config, "") with { HasDetail = false }];
}

internal sealed class CardGameCompoundEvent(CardGameRuleService rules)
    : CardGameEventAvailability(rules), IManagedEventDeclaration, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(2312, "card-game-compound",
        new(0, "initial", false, "三国英豪卡牌合成", "卡牌合成", "", "", "", null, null), SupportsNewSeason: false);

    public EventInfo[] ProjectInfo(EventConfiguration config) =>
        [Definition.DetailedInfo(config, "") with { HasDetail = false }];
}

internal abstract class CardGameEventAvailability(CardGameRuleService rules) : IManagedEventActivationCheck
{
    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration config, bool prepareState, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            rules.EnsureContentLoaded();
            return ValueTask.FromResult(new ManagedEventAvailability(null));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            return ValueTask.FromResult(new ManagedEventAvailability("无法读取活动卡牌内容。"));
        }
    }
}

internal static class CardGameRegistration
{
    internal static void AddCardGame(this IServiceCollection services, IConfiguration config)
    {
        var town = byte.Parse(config["CardGame:Town"] ?? "2", System.Globalization.CultureInfo.InvariantCulture);
        var area = byte.Parse(config["CardGame:Area"] ?? "0", System.Globalization.CultureInfo.InvariantCulture);
        var x = int.Parse(config["CardGame:X"] ?? "535", System.Globalization.CultureInfo.InvariantCulture);
        var y = int.Parse(config["CardGame:Y"] ?? "224", System.Globalization.CultureInfo.InvariantCulture);
        if (x is < 0 or > 2000 || y is < 0 or > 1000)
            throw new ArgumentException("活动 NPC 坐标超出支持范围。");
        services.TryAddSingleton(new CardGameEntrance(town, area, x, y));
        services.TryAddSingleton<CardGameRuleService>();
        services.TryAddSingleton<ICardGameDomainService, CardGameDomainService>();
        services.AddManagedEvent<CardGameEvent>();
        services.AddManagedEvent<CardGameCompoundEvent>();
        services.AddScoped<CardGameDailyRefresh>();
        services.AddScheduledTaskFactory(sp => new("card-game.daily-refresh",
            new DailyResetTaskSchedule(sp.GetRequiredService<IDailyResetRuleService>()), typeof(CardGameDailyRefresh)));
    }
}

internal sealed class CardGameDailyRefresh(ISelectedSessionSnapshotQuery sessions, IEventManagementDomainService managed,
    ICommandProjections projections, TimeProvider clock) : IScheduledGameplayTask
{
    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext context, ScheduledTaskContext scheduled,
        CancellationToken ct)
    {
        var online = sessions.Snapshot();
        if (online.Count > 0 && await managed.IsOpenAsync<CardGameEvent>(clock.GetUtcNow(), ct))
            await projections.ProjectAsync(new NotificationAudience.TheseSessions(online),
                new EventsChanged(new EventRefreshReason.EventSignal(CardGameEvent.Definition.EventId, "day-reset")), ct);
        return ScheduledTaskBusinessResult.Success;
    }
}
