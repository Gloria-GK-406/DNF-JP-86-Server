using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal sealed class DiceBoardEvent : IManagedEventDeclaration, IManagedEventParameters, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(9797, "dice-board",
        new(0, "initial", false, "骰子棋盘", "骰子棋盘", "在城镇普通聊天输入 !dice 查看棋盘。", "", "", null, null)
        { Parameters = DiceBoardRewards.Default.ToParameters() }, SupportsNewSeason: true);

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

    public JsonElement ConfigureParameters(JsonElement? submitted) => DiceBoardRewards.Read(submitted).ToParameters();

    public JsonElement? DescribeParameters(EventConfiguration configuration) => DiceBoardRewards.Read(configuration.Parameters).ToParameters();
}

internal sealed record DiceBoardRewards(int TileGold, int LapGold)
{
    internal static DiceBoardRewards Default { get; } = new(100, 1_000);

    internal JsonElement ToParameters() => JsonSerializer.SerializeToElement(new { tileGold = TileGold, lapGold = LapGold });

    internal static DiceBoardRewards Read(JsonElement? parameters)
    {
        if (parameters is not { } value) return Default;
        if (value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Count() != 2
            || !TryReadGold(value, "tileGold", out var tileGold) || !TryReadGold(value, "lapGold", out var lapGold))
            throw new ArgumentException("金币格和过圈奖励均需为 0–100000 的整数。");
        return new(tileGold, lapGold);
    }

    private static bool TryReadGold(JsonElement value, string name, out int gold)
    {
        gold = 0;
        return value.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out gold) && gold is >= 0 and <= 100_000;
    }
}

internal static class DiceBoardRegistration
{
    internal static IServiceCollection AddDiceBoard(this IServiceCollection services)
    {
        services.AddManagedEvent<DiceBoardEvent>();
        services.AddSingleton<IDiceBoardDomainService, DiceBoardDomainService>();
        return services;
    }
}
