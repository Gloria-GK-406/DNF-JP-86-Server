using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal sealed class BingoEvent(BingoNativeSettings native, IBingoNativeDefinitionSource content,
    IStackableActionDefinitionSource actions, IItemPlacementRuleService placement)
    : IManagedEventDeclaration, IManagedEventParameters, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    public static ManagedEventDefinition Definition { get; } = new(9696, "bingo",
        new(0, "initial", false, "数字揭秘赢好礼", "数字揭秘赢好礼", "在活动图标打开数字棋盘；文字模式可在普通聊天输入 !bingo。", "", "", null, null)
        { Parameters = BingoRules.ToParameters(BingoRules.Default) }, SupportsNewSeason: true);

    private const int NativeHudEventId = 106;

    public EventInfo[] ProjectInfo(EventConfiguration configuration)
    {
        var calendar = Definition.DetailedInfo(configuration, "");
        return native.Enabled
            ? [calendar, calendar with { EventId = NativeHudEventId, HasDetail = false, StartNotice = "", EndNotice = "" }]
            : [calendar];
    }

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        if (!native.Enabled) return new(null);
        if (await content.ReadAsync(ct).ConfigureAwait(false) is not { } definition)
            return new("PVF is missing the native Bingo board or reward table.");
        for (var band = 0; band < BingoNativeContent.BoxBands; band++)
            if (await actions.GetAsync(BingoNativeContent.FirstBoxItemId + band, ct).ConfigureAwait(false)
                is not { Action: StackableActionDefinition.BingoAction, IsReadable: true, BingoMaximumNumber: { } maximum }
                || maximum != (band + 1) * BingoNativeRules.NumberBandWidth)
                return new("PVF is missing a native Bingo cube.");
        foreach (var itemId in definition.Rewards.Select(reward => reward.ItemId).Distinct())
            if (await placement.PlacementForAsync(itemId, ct).ConfigureAwait(false) is not
                { WorldClass: ItemWorldClass.Interchangeable, Destination.Space: not (BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot) })
                return new($"PVF is missing native Bingo reward item {itemId}.");
        return new(null);
    }

    public JsonElement ConfigureParameters(JsonElement? submitted) => BingoRules.ToParameters(BingoRules.Read(submitted));

    public JsonElement? DescribeParameters(EventConfiguration configuration) => BingoRules.ToParameters(BingoRules.Read(configuration.Parameters));
}

internal sealed record BingoRules(int DailyCubes, int GoldPerLine, int BoxDropPercent)
{
    public static BingoRules Default { get; } = new(3, 1_000, 5);

    public static JsonElement ToParameters(BingoRules rules) =>
        JsonSerializer.SerializeToElement(new { dailyCubes = rules.DailyCubes, goldPerLine = rules.GoldPerLine, boxDropPercent = rules.BoxDropPercent });

    public static BingoRules Read(JsonElement? submitted)
    {
        if (submitted is not { } value) return Default;
        if (value.ValueKind != JsonValueKind.Object
            || value.EnumerateObject().Any(property => property.Name is not ("dailyCubes" or "goldPerLine" or "boxDropPercent"))
            || value.EnumerateObject().Select(property => property.Name).Distinct().Count() != value.EnumerateObject().Count()
            || !value.TryGetProperty("dailyCubes", out var daily) || daily.ValueKind != JsonValueKind.Number
            || !daily.TryGetInt32(out var limit) || limit is < 1 or > 30
            || !value.TryGetProperty("goldPerLine", out var gold) || gold.ValueKind != JsonValueKind.Number
            || !gold.TryGetInt32(out var amount) || amount is < 1 or > 100_000)
            throw new ArgumentException("宾果每日箱数需为 1–30，单档金币需为 1–100000。");
        var chance = Default.BoxDropPercent;
        if (value.TryGetProperty("boxDropPercent", out var box)
            && (box.ValueKind != JsonValueKind.Number || !box.TryGetInt32(out chance) || chance is < 0 or > 100))
            throw new ArgumentException("数字揭秘赢好礼的箱子掉率须为 0–100 的整数。");
        return new(limit, amount, chance);
    }
}

internal static class BingoRegistration
{
    internal static IServiceCollection AddBingo(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(new BingoNativeSettings(configuration.GetValue("Bingo:EnableNativeBoard", false)));
        services.AddSingleton<BingoNativeDomainService>();
        services.AddSingleton<IBingoNativeDomainService>(sp => sp.GetRequiredService<BingoNativeDomainService>());
        services.AddManagedEvent<BingoEvent>();
        services.AddSingleton<BingoDungeonRuleService>();
        services.AddSingleton<IWorldDropContribution, BingoWorldDrop>();
        services.AddSingleton<BingoTownNpcRuleService>();
        services.AddSingleton<IBingoDomainService, BingoDomainService>();
        return services;
    }
}
