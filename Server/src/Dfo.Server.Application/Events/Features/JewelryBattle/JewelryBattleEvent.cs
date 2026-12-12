using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal sealed class JewelryBattleEvent(JewelryBattleRuleService rules)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(JewelryBattleView.EventId, "jewelry-battle",
        new(0, "initial", false, "宝石争夺战", "宝石争夺战", "在赛丽亚房间向卡西提交悬赏令参加。", "", "", null, null),
        SupportsNewSeason: true)
    {
        TownNpcs = [new(JewelryBattleRuleService.Entrance)],
        Deployment = new("JewelryBattle") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
        Calendar = [new() { HasDetail = false }],
    };

    public ValueTask<bool> CanPlaceTownNpcsAsync(CancellationToken ct) => rules.CanPlaceEntranceAsync(ct);

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => rules.CheckAvailabilityAsync(ct);
}

internal sealed record JewelryBattleOptions(bool DailyTicketMail, bool RewardsEnabled, int FragmentDropPercent);
