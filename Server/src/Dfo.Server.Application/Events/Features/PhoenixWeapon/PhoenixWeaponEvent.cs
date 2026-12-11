using System.Text.Json;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

public sealed class PhoenixWeaponEvent(PhoenixWeaponRuleService rules,
    IPhoenixWeaponPersistence progress) : IManagedEventDeclaration,
    IManagedEventParameters, IManagedEventActivationCheck, IManagedEventConfigurationConstraint
{
    internal const int ShortSword = 401000003;
    internal const int Katana = 401010003;
    internal const int RequiemBox = 10005172;
    /// <summary>The progress signal sent when a reinforcement made the upgrade reward claimable.</summary>
    public const string UpgradeRewardKind = "upgrade-reward";

    public static ManagedEventDefinition Definition { get; } = new(30542, "phoenix-weapon",
        new(0, "initial", false, "凤凰武器活动", "凤凰武器",
            "本期首次进入游戏时，武器礼盒寄给当前角色。城镇聊天输入 !phoenix 查看活动进度。", "", "", null, null)
        { Parameters = PhoenixWeaponRuleService.DefaultParameters }, SupportsNewSeason: true)
    {
        Calendar = [new()],
    };

    public JsonElement ConfigureParameters(JsonElement? submitted) => rules.ConfigureParameters(submitted);

    public JsonElement? DescribeParameters(EventConfiguration configuration) => configuration.Parameters;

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
        services.AddManagedEventClearProgress<PhoenixWeaponEvent, PhoenixWeaponClearSubscriber>();
        services.AddDomainSubscriber<EquipmentReinforced, PhoenixWeaponReinforcementSubscriber>(
            $"{Definition.TypeKey}.equipment-reinforced", DomainEventDeliveryPolicy.Reliable);
        services.AddSingleton<PhoenixWeaponRuleService>();
        services.AddSingleton<IPhoenixWeaponDomainService, PhoenixWeaponDomainService>();
        services.AddSingleton<IPackageOpeningParticipant, PhoenixStarterOpeningParticipant>();
    }
}
