using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

public sealed class PhoenixWeaponEvent(PhoenixWeaponRuleService rules,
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
            "本期首次进入游戏时，武器礼盒寄给当前角色。城镇聊天输入 !phoenix 查看活动进度。", "", "", null, null)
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

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) =>
        configuration.EndsAt?.ToUnixTimeSeconds() > int.MaxValue
            ? ValueTask.FromResult(new ManagedEventAvailability("活动截止时间超出道具期限范围。"))
            : rules.CheckWeaponContentAsync(ct);

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt,
        DateTimeOffset endsAt, CancellationToken ct)
    {
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt)
            && await progress.HasProgressAsync(current.SeasonId, ct).ConfigureAwait(false))
            throw new ArgumentException("已寄出的凤凰武器礼盒及武器使用本期截止时间。改期请新建期次。");
    }

    internal static void Register(IServiceCollection services)
    {
        services.AddManagedEvent<PhoenixWeaponEvent>();
        services.AddSingleton<PhoenixWeaponRuleService>();
        services.AddSingleton<IPhoenixWeaponDomainService, PhoenixWeaponDomainService>();
    }
}
