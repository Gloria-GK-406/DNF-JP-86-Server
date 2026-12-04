using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

public sealed class PhoenixWeaponEvent(IItemPlacementRuleService items, IPackageOpeningDefinitionSource packages,
    IPhoenixWeaponPersistence progress) : IManagedEventDeclaration, IManagedEventInfoContribution,
    IManagedEventParameters, IManagedEventActivationCheck, IManagedEventConfigurationConstraint
{
    internal const int ShortSword = 401000003;
    internal const int Katana = 401010003;
    internal const int RequiemBox = 10005172;
    internal const int DailyLimit = 15;
    internal const int ClearsPerReinforcement = 3;
    internal const int MaxClears = 99;

    public static ManagedEventDefinition Definition { get; } = new(30542, "phoenix-weapon",
        new(0, "initial", false, "凤凰武器活动", "凤凰武器",
            "城镇普通聊天输入 !phoenix 查看资格、领取方式和推荐地下城进度。", "", "", null, null)
        { Parameters = DefaultParameters }, SupportsNewSeason: true);

    private static JsonElement DefaultParameters => JsonSerializer.SerializeToElement(new { permanentClears = MaxClears });

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public JsonElement ConfigureParameters(JsonElement? submitted)
    {
        if (submitted is null) return DefaultParameters;
        if (submitted is not { ValueKind: JsonValueKind.Object } value
            || value.EnumerateObject().ToArray() is not [{ Name: "permanentClears", Value: var clears }]
            || clears.ValueKind != JsonValueKind.Number || !clears.TryGetInt32(out var threshold)
            || threshold is < ClearsPerReinforcement or > MaxClears)
            throw new ArgumentException("永久化所需通关数必须为 3 到 99 之间的整数。");
        return JsonSerializer.SerializeToElement(new { permanentClears = threshold });
    }

    public JsonElement? DescribeParameters(EventConfiguration configuration) => configuration.Parameters;
    internal static int PermanentClears(EventConfiguration configuration) =>
        configuration.Parameters?.GetProperty("permanentClears").GetInt32() ?? MaxClears;

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        if (configuration.EndsAt?.ToUnixTimeSeconds() > int.MaxValue)
            return new("活动截止时间超出道具期限范围。");
        try
        {
            foreach (var template in new[] { ShortSword, ShortSword + 1, Katana, Katana + 1 })
            {
                if (await items.PlacementForAsync(template, ct).ConfigureAwait(false) is not
                    { WorldClass: ItemWorldClass.Equipment, Lifetime.IsLimited: false }
                    || await items.WornSlotForAsync(template, ct).ConfigureAwait(false) != EquipmentGrowthDomainService.WeaponSlot)
                    return new("当前内容缺少可用的凤凰武器模板。");
            }
            return await items.PlacementForAsync(RequiemBox, ct).ConfigureAwait(false) is
                    { WorldClass: ItemWorldClass.Interchangeable, Lifetime.IsLimited: false }
                && await packages.GetAsync(RequiemBox, ct).ConfigureAwait(false) is
                    { Kind: OpeningPackageKind.Selection, SelectionCount: 1, Diagnostics.IsEmpty: true } box
                && box.Categories.Any(category => category.Rewards.Any(reward => reward.Upgrade == 12))
                ? new(null) : new("当前内容缺少可开启的 +12 镇魂武器礼盒。");
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new($"无法读取凤凰武器活动内容。{error.Message}");
        }
    }

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt,
        DateTimeOffset endsAt, CancellationToken ct)
    {
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt)
            && await progress.HasProgressAsync(current.SeasonId, ct).ConfigureAwait(false))
            throw new ArgumentException("已寄出的凤凰武器使用本期截止时间。改期请新建期次。");
    }

    internal static void Register(IServiceCollection services)
    {
        services.AddManagedEvent<PhoenixWeaponEvent>();
        services.AddSingleton<IPhoenixWeaponDomainService, PhoenixWeaponDomainService>();
    }
}
