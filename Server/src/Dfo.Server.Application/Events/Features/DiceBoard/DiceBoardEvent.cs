using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal sealed class DiceBoardEvent : IManagedEventDeclaration, IManagedEventParameters, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(9797, "dice-board",
        new(0, "initial", false, "骰子棋盘", "骰子棋盘", "在城镇普通聊天输入 !dice 查看棋盘。", "", "", null, null)
        { Parameters = DiceBoardRuleService.ConfigureParameters(null) }, SupportsNewSeason: true);

    // A21 lazily registers the native board handlers when EVENT_INFO includes this identity.
    private const int NativeEventId = 0x91;

    public EventInfo[] ProjectInfo(EventConfiguration configuration)
    {
        var info = Definition.DetailedInfo(configuration, "");
        return
        [
            info with { EventId = NativeEventId, HasDetail = false, StartNotice = "", EndNotice = "" },
            info with
            {
                Description = $"{configuration.Description} 点击疲劳值上方的骰子图标，也可在城镇输入 !dice open。".Trim(),
            },
        ];
    }

    public JsonElement ConfigureParameters(JsonElement? submitted) => DiceBoardRuleService.ConfigureParameters(submitted);

    public JsonElement? DescribeParameters(EventConfiguration configuration) => DiceBoardRuleService.DescribeParameters(configuration);
}

internal static class DiceBoardRegistration
{
    internal static IServiceCollection AddDiceBoard(this IServiceCollection services)
    {
        services.AddManagedEvent<DiceBoardEvent>();
        services.AddSingleton<DiceBoardRuleService>();
        services.AddSingleton<IDiceBoardDomainService, DiceBoardDomainService>();
        return services;
    }
}
