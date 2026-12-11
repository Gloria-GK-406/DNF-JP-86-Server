using System.Collections.Immutable;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class ManagedEventDeclarationValidationTests
{
    [Fact]
    public void Declared_and_contributed_calendars_cannot_coexist() =>
        AssertRejected<CalendarAndContribution>("keep one source");

    [Fact]
    public void A_marker_cannot_carry_a_link() => AssertRejected<LinkedMarker>("cannot carry a link");

    [Fact]
    public void A_detailed_calendar_identity_has_one_owner() =>
        AssertRejected<DetailedOwner, DetailedClash>("Calendar identity 4321 is declared by 'fixture-detailed-owner'");

    [Fact]
    public void Markers_may_share_an_identity()
    {
        var services = new ServiceCollection().AddManagedEvent<SharedMarker>().AddManagedEvent<SharedMarkerPeer>();
        Assert.Equal(2, services.Count(service => service.ServiceType == typeof(RegisteredManagedEvent)));
    }

    [Fact]
    public void A_town_npc_has_one_owner() =>
        AssertRejected<NpcOwner, NpcClash>("Town NPC 20076 is placed by 'fixture-npc-owner'");

    [Fact]
    public void Controlled_content_has_one_owner() =>
        AssertRejected<ContentOwner, ContentClash>("Controlled dungeon 700 belongs to both");

    [Fact]
    public void A_scheduled_dungeon_must_be_controlled_content() =>
        AssertRejected<UncontrolledSchedule>("Scheduled dungeon 701");

    [Fact]
    public void A_deployment_section_is_a_unique_pascal_case_name()
    {
        AssertRejected<KebabSection>("must be a PascalCase name");
        AssertRejected<SectionOwner, SectionClash>("Deployment section 'Fixture' is used by");
    }

    [Fact]
    public void A_switched_town_npc_surface_needs_a_placement() =>
        AssertRejected<SwitchWithoutNpc>("switches town NPCs but places none");

    [Fact]
    public void A_deployment_fallback_is_another_key_for_a_switched_surface()
    {
        AssertRejected<FallbackWithoutSwitch>("must be another PascalCase key");
        AssertRejected<FallbackToItself>("must be another PascalCase key");
    }

    [Fact]
    public void Town_npc_qualifiers_need_placements_and_other_events()
    {
        AssertRejected<AwaitWithoutNpc>("qualifies town NPCs but places none");
        AssertRejected<OpenWithItself>("Invalid or repeated linked event");
    }

    private static void AssertRejected<T>(string message) where T : class, IManagedEventDeclaration
    {
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddManagedEvent<T>());
        Assert.Contains(message, error.Message);
    }

    private static void AssertRejected<TRegistered, TIncoming>(string message)
        where TRegistered : class, IManagedEventDeclaration where TIncoming : class, IManagedEventDeclaration
    {
        var services = new ServiceCollection().AddManagedEvent<TRegistered>();
        var error = Assert.Throws<InvalidOperationException>(() => services.AddManagedEvent<TIncoming>());
        Assert.Contains(message, error.Message);
    }

    private static ManagedEventDefinition Fixture(int id, string key) =>
        new(id, $"fixture-{key}", new(0, "initial", false, "fixture", "fixture", "", "", "", null, null), SupportsNewSeason: false);

    private static readonly TownNpcPlacement Npc = new(2, 2, new(780, 210) { NpcId = 20076 }, FacesLeft: true);

    private sealed class CalendarAndContribution : IManagedEventDeclaration, IManagedEventInfoContribution
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9101, "both") with { Calendar = [new()] };
        public EventInfo[] ProjectInfo(EventConfiguration configuration) => [];
    }

    private sealed class LinkedMarker : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9102, "linked-marker") with
        {
            Calendar = [ManagedEventCalendarRow.Marker(4000) with { LinkKey = "window/0/0" }],
        };
    }

    private sealed class DetailedOwner : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9103, "detailed-owner") with
        {
            Calendar = [new() { ClientEventId = 4321 }],
        };
    }

    private sealed class DetailedClash : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9104, "detailed-clash") with
        {
            Calendar = [ManagedEventCalendarRow.Marker(4321)],
        };
    }

    private sealed class SharedMarker : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9105, "shared-marker") with
        {
            Calendar = [new(), ManagedEventCalendarRow.Marker(69)],
        };
    }

    private sealed class SharedMarkerPeer : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9106, "shared-marker-peer") with
        {
            Calendar = [new(), ManagedEventCalendarRow.Marker(69)],
        };
    }

    private sealed class NpcOwner : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9107, "npc-owner") with { TownNpcs = [new(Npc)] };
    }

    private sealed class NpcClash : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9108, "npc-clash") with { TownNpcs = [new(Npc)] };
    }

    private sealed class ContentOwner : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9109, "content-owner") with
        {
            ControlledContent = new() { Dungeons = [700] },
        };
    }

    private sealed class ContentClash : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9110, "content-clash") with
        {
            ControlledContent = new() { Dungeons = [700, 702] },
        };
    }

    private sealed class UncontrolledSchedule : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9111, "uncontrolled") with
        {
            ControlledContent = new() { Dungeons = [700] },
            ScheduledTargets = new() { Dungeons = new(10, [700, 701]) },
        };
    }

    private sealed class KebabSection : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9112, "kebab") with { Deployment = new("fixture-kebab") };
    }

    private sealed class SectionOwner : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9113, "section-owner") with { Deployment = new("Fixture") };
    }

    private sealed class SectionClash : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9114, "section-clash") with { Deployment = new("Fixture") };
    }

    private sealed class SwitchWithoutNpc : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9115, "switch-without-npc") with
        {
            Deployment = new("Switched") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
        };
    }

    private sealed class FallbackWithoutSwitch : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9116, "fallback-without-switch") with
        {
            TownNpcs = [new(Npc)],
            Deployment = new("Unswitched")
            {
                Fallbacks = ImmutableDictionary<ManagedEventSurface, string>.Empty.Add(ManagedEventSurface.TownNpc, "EnableNative"),
            },
        };
    }

    private sealed class FallbackToItself : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9117, "fallback-to-itself") with
        {
            TownNpcs = [new(Npc)],
            Deployment = new("Looped")
            {
                SwitchedSurfaces = [ManagedEventSurface.TownNpc],
                Fallbacks = ImmutableDictionary<ManagedEventSurface, string>.Empty.Add(ManagedEventSurface.TownNpc, "EnableTownNpc"),
            },
        };
    }

    private sealed class AwaitWithoutNpc : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9118, "await-without-npc") with
        {
            TownNpcsAwaitConfiguration = true,
        };
    }

    private sealed class OpenWithItself : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = Fixture(9119, "open-with-itself") with
        {
            TownNpcs = [new(Npc)],
            TownNpcsOpenWith = [9119],
        };
    }
}
