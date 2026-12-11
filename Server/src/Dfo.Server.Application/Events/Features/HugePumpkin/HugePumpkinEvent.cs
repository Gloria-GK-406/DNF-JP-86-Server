using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class HugePumpkinEvent(HugePumpkinRuleService rules)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    public static ManagedEventDefinition Definition { get; } = new(HugePumpkinDailyBuff.EventId, "huge-pumpkin",
        new(0, "initial", false, "巨型南瓜", "巨型南瓜",
            "20级起，通关推荐地下城得斧头。城镇普通聊天输入 !pumpkin 查看，!pumpkin hit 击打，!pumpkin trade 兑换。",
            "", "", null, null), SupportsNewSeason: true)
    {
        TownNpcs = [..HugePumpkinRuleService.TownNpcs.Select(npc => new ManagedEventTownNpc(npc))],
        Deployment = new("HugePumpkin") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
    };

    public EventInfo[] ProjectInfo(EventConfiguration c) => [Definition.DetailedInfo(c, "chn hit huge pumpkin/0/0")];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration c, bool prepareState, CancellationToken ct) =>
        rules.CheckAvailabilityAsync(c, prepareState, ct);
}
