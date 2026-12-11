using System.Collections.Immutable;
using Dfo.Server.Abstractions.World;
using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class BingoEvent(BingoNativeSettings native, BingoNativeRuleService nativeRules, BingoRuleService rules,
    BingoTownNpcRuleService town)
    : IManagedEventDeclaration, IManagedEventParameters, IManagedEventInfoContribution, IManagedEventActivationCheck,
      IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(9696, "bingo",
        new(0, "initial", false, "数字揭秘赢好礼", "数字揭秘赢好礼", "在活动图标打开数字棋盘；文字模式可在普通聊天输入 !bingo。", "", "", null, null)
        { Parameters = BingoRuleService.DefaultParameters }, SupportsNewSeason: true)
    {
        // The native board is opened from this NPC, so enabling it also places the NPC unless configured otherwise.
        Deployment = new("Bingo")
        {
            SwitchedSurfaces = [ManagedEventSurface.TownNpc],
            Fallbacks = ImmutableDictionary<ManagedEventSurface, string>.Empty.Add(ManagedEventSurface.TownNpc, "EnableNativeBoard"),
        },
    };

    public async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        await town.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } guide ? [guide] : [];

    private const int NativeHudEventId = 106;

    public EventInfo[] ProjectInfo(EventConfiguration configuration)
    {
        var calendar = Definition.DetailedInfo(configuration, "");
        return native.Enabled
            ? [calendar, calendar with { EventId = NativeHudEventId, HasDetail = false, StartNotice = "", EndNotice = "" }]
            : [calendar];
    }

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => native.Enabled
        ? nativeRules.CheckAvailabilityAsync(ct)
        : ValueTask.FromResult(new ManagedEventAvailability(null));

    public JsonElement ConfigureParameters(JsonElement? submitted) => rules.Configure(submitted);

    public JsonElement? DescribeParameters(EventConfiguration configuration) => rules.Describe(configuration);
}

internal static class BingoRegistration
{
    internal static IServiceCollection AddBingo(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(new BingoNativeSettings(configuration.GetValue("Bingo:EnableNativeBoard", false)));
        services.AddSingleton<BingoNativeRuleService>();
        services.AddSingleton<BingoNativeDomainService>();
        services.AddSingleton<IBingoNativeDomainService>(sp => sp.GetRequiredService<BingoNativeDomainService>());
        services.AddStackableUseParticipant<BingoBoxUse>();
        services.AddManagedEvent<BingoEvent>();
        services.AddManagedEventClearProgress<BingoEvent, BingoClearSubscriber>();
        services.AddSingleton<BingoRuleService>();
        services.AddSingleton<IWorldDropContribution, BingoWorldDrop>();
        services.AddSingleton<BingoTownNpcRuleService>();
        services.AddSingleton<IBingoDomainService, BingoDomainService>();
        services.AddNpcShopParticipant<IBingoDomainService>([BingoTownNpcRuleService.NpcId], [],
            (bingo, visit, ct) => bingo.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        return services;
    }
}
