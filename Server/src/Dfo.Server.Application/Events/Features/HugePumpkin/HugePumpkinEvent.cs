using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class HugePumpkinEvent(HugePumpkinEvent.Rules defaults, IItemPlacementRuleService items)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    public const int MinimumLevel = 20;
    public const int Axe = 10006460;
    public const int Fragment = 10006464;
    public const int Candy = 10006461;
    internal const int FarmerNpcId = 20108;
    internal const byte PlazaTown = 2;
    internal const byte PlazaArea = 2;

    internal static IReadOnlyList<TownNpcPlacement> TownNpcs { get; } =
    [
        new(PlazaTown, PlazaArea, new(680, 210) { NpcId = FarmerNpcId }, FacesLeft: false),
        new(PlazaTown, PlazaArea, new(800, 210) { NpcId = 20109 }, FacesLeft: true),
    ];

    public static ManagedEventDefinition Definition { get; } = new(HugePumpkinDailyBuff.EventId, "huge-pumpkin",
        new(0, "initial", false, "巨型南瓜", "巨型南瓜",
            "20级起，通关推荐地下城得斧头。城镇普通聊天输入 !pumpkin 查看，!pumpkin hit 击打，!pumpkin trade 兑换。",
            "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration c) => [Definition.DetailedInfo(c, "chn hit huge pumpkin/0/0")];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration c, bool prepareState, CancellationToken ct)
    {
        var rules = FrozenRules(c) ?? defaults;
        if (rules.MaximumHp is < 2 or > 100_000 || rules.StageCandy is < 1 or > 100)
            return new("南瓜最大 HP 需为 2 至 100000，阶段糖果数量需为 1 至 100。");
        if (!prepareState && !c.Enabled) return new(null);
        foreach (var id in new[] { Axe, Fragment, Candy })
        {
            if (await items.PlacementForAsync(id, ct) is not { WorldClass: ItemWorldClass.Interchangeable })
                return new($"南瓜活动道具 {id} 不可用。");
        }
        return new(null, prepareState ? JsonSerializer.SerializeToElement(rules) : null);
    }

    internal static Rules? FrozenRules(EventConfiguration c) => c.State?.Deserialize<Rules>();

    internal sealed record Rules(int MaximumHp, int StageCandy);
}
