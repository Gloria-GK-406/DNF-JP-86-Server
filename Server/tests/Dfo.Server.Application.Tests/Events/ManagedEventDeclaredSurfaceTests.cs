using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class ManagedEventDeclaredSurfaceTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);
    private static readonly EventConfiguration Open =
        new(3, "season", true, "标题", "简称", "说明", "开始公告", "结束公告", At.AddDays(-1), At.AddDays(1));

    public static TheoryData<string> HandwrittenCalendars => ["kronos", "heras", "epic-road", "sao-tower"];

    [Theory]
    [MemberData(nameof(HandwrittenCalendars))]
    public void Declared_calendar_rows_encode_like_the_handwritten_contribution(string name)
    {
        var (handwritten, definition) = name switch
        {
            "kronos" => (new KronosEntranceEvent(null!).ProjectInfo(Open), KronosEntranceEvent.Definition with
            {
                Calendar = [new() { ClientEventId = KronosEntranceEvent.ClientVisibilityEventId }, ManagedEventCalendarRow.Marker(69)],
            }),
            "heras" => (new HerasEntranceEvent().ProjectInfo(Open), HerasEntranceEvent.Definition with
            {
                Calendar = [new() { HasDetail = false, CarriesNotices = false }],
            }),
            "epic-road" => (new EpicRoadEvent().ProjectInfo(Open), EpicRoadEvent.Definition with
            {
                Calendar = [new() { HasDetail = false }],
            }),
            "sao-tower" => (new SaoTowerEntranceEvent().ProjectInfo(Open), SaoTowerEntranceEvent.Definition with
            {
                Calendar = [new() { LinkKey = "sao aincrad event/0/0" }],
            }),
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };

        var declared = ManagedEventCalendarProjection.Project(new(typeof(object), definition, new object()), Open);

        Assert.Equal(EventInformationPayloadCodec.Encode(handwritten), EventInformationPayloadCodec.Encode(declared));
    }

    [Fact]
    public async Task Declared_calendar_rows_follow_the_open_state_and_the_dynamic_surface()
    {
        var definition = Definition(9001) with
        {
            Calendar = [new() { ClientSettings = [7, 8] }, ManagedEventCalendarRow.Marker(4321)],
        };
        var service = Calendar(new RegisteredManagedEvent(typeof(DescribedCalendar), definition, new DescribedCalendar()));

        var open = await service.GetEventInfoListAsync(new(1), At, default);
        Assert.Equal([9001, 4321], open.Select(row => row.EventId));
        Assert.Equal("说明 第 season 期。", open[0].Description);
        Assert.Equal([7u, 8u], open[0].ClientSettings);
        Assert.Equal(("", ""), (open[1].StartNotice, open[1].EndNotice));
        Assert.Empty(await service.GetEventInfoListAsync(new(1), At.AddDays(2), default));
    }

    [Fact]
    public async Task Declared_town_npc_follows_area_open_state_and_change_filter()
    {
        var npcs = TownNpcs(new Towns(), [Placed(9001)]);

        var shown = Assert.Single(await npcs.ReadDisplaysAsync(2, 2, null, At, default));
        Assert.True(shown.Visible);
        Assert.Equal(Guide, shown.Placement);
        Assert.False(Assert.Single(await npcs.ReadDisplaysAsync(2, 2, 9001, At.AddDays(2), default)).Visible);
        Assert.Empty(await npcs.ReadDisplaysAsync(2, 3, null, At, default));
        Assert.Empty(await npcs.ReadDisplaysAsync(2, 2, 9002, At, default));
    }

    [Theory]
    [InlineData("plaza.map")]
    [InlineData("(r)plaza.map")]
    [InlineData("(f)plaza.map")]
    public async Task A_static_placement_in_the_area_or_a_regional_variant_wins(string map)
    {
        var npcs = TownNpcs(new Towns(map), [Placed(9001)]);

        Assert.Empty(await npcs.ReadDisplaysAsync(2, 2, null, At, default));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public async Task A_switched_town_npc_needs_its_deployment_key(string? value, bool shown)
    {
        var switched = new RegisteredManagedEvent(typeof(object), Placed(9001).Definition with
        {
            Deployment = new("Fixture") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
        }, new object());
        var settings = value is null ? [] : new Dictionary<string, string?> { ["Fixture:EnableTownNpc"] = value };
        var npcs = TownNpcs(new Towns(), [switched], settings);

        Assert.Equal(shown ? 1 : 0, (await npcs.ReadDisplaysAsync(2, 2, null, At, default)).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_dynamic_surface_adds_placements_and_content_prerequisites(bool prerequisite)
    {
        var extra = new TownNpcPlacement(2, 2, new(10, 20) { NpcId = 30001 }, FacesLeft: false);
        var dynamic = new DynamicNpcs(prerequisite, extra);
        var registered = new RegisteredManagedEvent(typeof(DynamicNpcs), Placed(9001).Definition, dynamic);
        var npcs = TownNpcs(new Towns(), [registered]);

        var displays = await npcs.ReadDisplaysAsync(2, 2, null, At, default);

        Assert.Equal(prerequisite ? [Guide, extra] : [], displays.Select(display => display.Placement));
    }

    [Theory]
    [InlineData("plaza.map", false)]
    [InlineData("(r)plaza.map", false)]
    [InlineData("other.map", true)]
    public async Task Growth_support_guide_is_placed_only_where_content_does_not_already_place_it(string staticMap, bool placed)
    {
        var towns = new Towns(staticMap, GrowthSupportEvent.Guide.Position.NpcId);
        var registered = new RegisteredManagedEvent(typeof(object), GrowthSupportEvent.Definition, new object());
        var settings = new Dictionary<string, string?> { ["GrowthSupport:EnableTownNpc"] = "true" };

        var declared = await TownNpcs(towns, [registered], settings).ReadDisplaysAsync(
            GrowthSupportEvent.Guide.TownId, GrowthSupportEvent.Guide.AreaId, null, At, default);

        Assert.Equal(placed ? [GrowthSupportEvent.Guide] : [], declared.Select(display => display.Placement));
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData(null, "true", true)]
    [InlineData("false", "true", false)]
    [InlineData("true", null, true)]
    public async Task An_unset_switch_takes_its_declared_fallback(string? own, string? fallback, bool shown)
    {
        var switched = new RegisteredManagedEvent(typeof(object), Placed(9001).Definition with
        {
            Deployment = new("Fixture")
            {
                SwitchedSurfaces = [ManagedEventSurface.TownNpc],
                Fallbacks = ImmutableDictionary<ManagedEventSurface, string>.Empty.Add(ManagedEventSurface.TownNpc, "EnableNative"),
            },
        }, new object());
        var settings = new Dictionary<string, string?> { ["Fixture:EnableTownNpc"] = own, ["Fixture:EnableNative"] = fallback };

        Assert.Equal(shown ? 1 : 0, (await TownNpcs(new Towns(), [switched], settings).ReadDisplaysAsync(2, 2, null, At, default)).Count);
    }

    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 1)]
    public async Task Town_npcs_awaiting_configuration_wait_for_the_event_or_a_linked_one(bool ownSaved, bool linkedSaved,
        int count)
    {
        var owner = new RegisteredManagedEvent(typeof(object), Placed(9001).Definition with
        {
            TownNpcsAwaitConfiguration = true,
            TownNpcsOpenWith = [9002],
        }, new object());
        var linked = new RegisteredManagedEvent(typeof(object), Definition(9002), new object());
        var saved = new Dictionary<int, EventConfiguration>();
        if (ownSaved) saved[9001] = Open with { Enabled = false };
        if (linkedSaved) saved[9002] = Open with { Enabled = false };

        Assert.Equal(count, (await TownNpcs(new Towns(), [owner, linked], saved: saved)
            .ReadDisplaysAsync(2, 2, null, At, default)).Count);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public async Task A_shared_npc_shows_while_its_event_or_a_linked_one_is_open(bool ownOpen, bool linkedOpen, bool visible)
    {
        var owner = new RegisteredManagedEvent(typeof(object), Placed(9001).Definition with { TownNpcsOpenWith = [9002] }, new object());
        var linked = new RegisteredManagedEvent(typeof(object), Definition(9002), new object());
        var saved = new Dictionary<int, EventConfiguration>
        {
            [9001] = Open with { Enabled = ownOpen },
            [9002] = Open with { Enabled = linkedOpen },
        };
        var npcs = TownNpcs(new Towns(), [owner, linked], saved: saved);

        Assert.Equal(visible, Assert.Single(await npcs.ReadDisplaysAsync(2, 2, null, At, default)).Visible);
        Assert.Single(await npcs.ReadDisplaysAsync(2, 2, 9002, At, default));
    }

    [Fact]
    public void A_shared_npc_needs_its_linked_event_registered()
    {
        var owner = new RegisteredManagedEvent(typeof(object), Placed(9001).Definition with { TownNpcsOpenWith = [9002] }, new object());

        Assert.Contains("unregistered managed event 9002",
            Assert.Throws<InvalidOperationException>(() => TownNpcs(new Towns(), [owner])).Message);
    }

    private static readonly TownNpcPlacement Guide = new(2, 2, new(780, 210) { NpcId = 20076 }, FacesLeft: true);

    private static ManagedEventDefinition Definition(int id) =>
        new(id, $"fixture-{id}", Open with { Revision = 0 }, SupportsNewSeason: false);

    private static RegisteredManagedEvent Placed(int id) =>
        new(typeof(object), Definition(id) with { TownNpcs = [new(Guide)] }, new object());

    private static ManagedEventConfigurationDomainService Configurations(RegisteredManagedEvent[] events,
        IReadOnlyDictionary<int, EventConfiguration>? saved = null) =>
        new(events, TestRequired.Absent<IEventPersistence>((_, args) =>
                ValueTask.FromResult(saved?.GetValueOrDefault((int)args![0]!))),
            new EventPeriodRuleService(), TestRequired.TransactionScope());

    private static EventManagementDomainService Calendar(params RegisteredManagedEvent[] events) =>
        new(Configurations(events), new UnusedLifecycle(), []);

    private static ManagedEventTownNpcDomainService TownNpcs(ITownDefinitionSource towns, RegisteredManagedEvent[] events,
        IDictionary<string, string?>? settings = null, IReadOnlyDictionary<int, EventConfiguration>? saved = null) =>
        new(Configurations(events, saved),
            new ManagedEventDeploymentSwitches(new ConfigurationBuilder().AddInMemoryCollection(settings ?? new Dictionary<string, string?>()).Build()),
            new ManagedEventTownNpcRuleService(towns), TimeProvider.System);

    private sealed class DescribedCalendar : IManagedEventDynamicSurface
    {
        public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared) =>
            [declared[0] with { Description = $"{declared[0].Description} 第 {configuration.SeasonId} 期。" }, ..declared[1..]];
    }

    private sealed class DynamicNpcs(bool prerequisite, TownNpcPlacement extra) : IManagedEventDynamicSurface
    {
        public ValueTask<bool> CanPlaceTownNpcsAsync(CancellationToken ct) => ValueTask.FromResult(prerequisite);

        public ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
            ValueTask.FromResult<IReadOnlyList<TownNpcPlacement>>(townId == extra.TownId && areaId == extra.AreaId ? [extra] : []);
    }

    /// <summary>Town 2 area 2 uses <c>Town/plaza.map</c>; <paramref name="staticMap"/> already places the NPC.</summary>
    private sealed class Towns(string? staticMap = null, int staticNpc = 20076) : ITownDefinitionSource
    {
        private static readonly TownDefinition Town = new(2, "fixture", [
            new(2, "Town/plaza.map", TownAreaKind.Normal, -1, -1),
            new(3, "Town/street.map", TownAreaKind.Normal, -1, -1)]);

        public ValueTask<IReadOnlyList<TownDefinition>> GetAllAsync(CancellationToken ct) =>
            ValueTask.FromResult<IReadOnlyList<TownDefinition>>([Town]);

        public ValueTask<TownDefinition?> GetAsync(int townId, CancellationToken ct) =>
            ValueTask.FromResult(townId == 2 ? Town : null);

        public ValueTask<MapGeometry?> GetMapGeometryAsync(string mapPath, CancellationToken ct) =>
            ValueTask.FromResult<MapGeometry?>(new([], [])
            {
                NpcPositions = mapPath == $"Town/{staticMap}" ? [new(0, 0) { NpcId = staticNpc }] : [],
            });
    }

    private sealed class UnusedLifecycle : IManagedEventLifecycleDomainService
    {
        public IReadOnlyList<int> EventIds => [];
        public ValueTask<ManagedEventActivationState?> AppliedAsync(int eventId, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<bool> ReconcileAsync(int eventId, DateTimeOffset now, CancellationToken ct, bool notifyClients = true) =>
            throw new NotSupportedException();
    }
}
