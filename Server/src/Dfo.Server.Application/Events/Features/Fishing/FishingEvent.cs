using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class FishingEvent(FishingRuleService rules, FishingTownNpcRuleService pond, TimeProvider clock)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    private const string PlayGuide = "从活动图标领取鱼饵，在暗黑城活动广场的池塘钓鱼。";

    // GM owns this local identity. The client-visible flag is the one declared in the pond NPC script.
    public static ManagedEventDefinition Definition { get; } = new(60095, "fishing",
        new(0, "initial", false, "钓鱼", "钓鱼", PlayGuide, "", "", null, null), SupportsNewSeason: true)
    {
        Calendar = [new() { ClientEventId = FishingTownNpcRuleService.VisibilityEventId }],
        // The pond and bait shop need these NPCs, so they follow the event once the GM has configured it.
        TownNpcsAwaitConfiguration = true,
    };

    public ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        pond.ReadPlacementsAsync(townId, areaId, ct);

    // The client shows its own identity's row; the play guide replaces the GM description there.
    public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared) =>
        [declared[0] with { Description = PlayGuide }];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        rules.CheckAvailabilityAsync(clock.GetUtcNow(), ct);
}
