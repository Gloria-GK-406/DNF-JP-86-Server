using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class PhantomAnvilEvent(PhantomAnvilRuleService rules) : IManagedEventDeclaration,
    IManagedEventActivationCheck, IManagedEventInfoContribution, IManagedEventDynamicSurface
{
    // A21 closes the anvil window if the player leaves X 2141–3279 or Y 181–449 (RVA 0x005D40E7).
    internal static TownNpcPlacement Entrance { get; } = new(PhantomAnvilClient.TownId, PhantomAnvilClient.AreaId,
        new(2440, 260) { NpcId = 367 }, FacesLeft: true);

    public static ManagedEventDefinition Definition { get; } = new(2453, "phantom-anvil",
        new(0, "initial", false, "幻影强化铁砧", "幻影铁砧", "在暗黑城活动广场使用幻影强化铁砧。", "", "", null, null),
        SupportsNewSeason: true)
    {
        TownNpcs = [new(Entrance)],
        Deployment = new("PhantomAnvil") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
    };

    // The anvil window, teleport landing and NPC share one placement judgement.
    public ValueTask<bool> CanPlaceTownNpcsAsync(CancellationToken ct) => rules.CanPlaceNpcAsync(ct);

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState,
        CancellationToken ct) => ValueTask.FromResult(new ManagedEventAvailability(
            rules.Enabled ? null : "当前服务未启用幻影强化候选。"));

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
        [Definition.DetailedInfo(configuration, "") with { EventId = PhantomAnvilClient.EventId }];
}
