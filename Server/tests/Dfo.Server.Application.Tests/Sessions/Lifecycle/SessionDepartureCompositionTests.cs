using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Protocol;
using Dfo.Server.Protocol.Game.SessionDeparture;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

/// <summary>
/// The test composition holds exactly what production registers, and every production participant and projection is
/// registered from its own domain or slice, with a slot and a segment from the two tables.
/// </summary>
[Trait("Category", "Unit")]
public sealed class SessionDepartureCompositionTests
{
    [Fact]
    public async Task The_composed_participants_are_the_registered_ones_and_every_production_one()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var composed = SessionDepartureComposition.Participants(world.Domain()).Select(participant => participant.GetType()).ToArray();
        var registered = Registered<ISessionDepartureParticipant>();
        var declared = Declared(typeof(SessionDepartureCoordinator).Assembly, typeof(ISessionDepartureParticipant));

        Assert.Equal(composed.Length, composed.Distinct().Count());
        Assert.Equal(Sorted(declared), Sorted(composed));
        Assert.Equal(Sorted(declared), Sorted(registered));
        Assert.All(SessionDepartureComposition.Participants(world.Domain()),
            participant => Assert.Contains(participant.Slot, SessionDepartureSlots.Ordered));
    }

    [Fact]
    public async Task The_composed_projections_are_the_registered_ones_one_per_notice()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var composed = SessionDepartureComposition.Projections(world.Xo.Game, world.Projections, world.ProjectionState,
            world.Parties, world.Xo.Ordering);
        var registered = Registered<ISessionDepartureNoticeProjection>();
        var declared = Declared(typeof(ProtocolModule).Assembly, typeof(ISessionDepartureNoticeProjection));

        Assert.Equal(Sorted(declared), Sorted(composed.Select(projection => projection.GetType())));
        Assert.Equal(Sorted(declared), Sorted(registered));
        Assert.Equal(composed.Count, composed.Select(projection => projection.NoticeType).Distinct().Count());
        // Building the delivery checks every segment against the table.
        _ = new SessionDepartureNoticeDelivery(composed, world.Xo.Ordering);
    }

    /// <summary>Every notice a production participant can hand over has a production projection.</summary>
    [Fact]
    public void Every_production_notice_has_a_projection()
    {
        var notices = typeof(ISessionDepartureNotice).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(ISessionDepartureNotice).IsAssignableFrom(type));
        var projected = Declared(typeof(ProtocolModule).Assembly, typeof(ISessionDepartureNoticeProjection))
            .Select(type => type.BaseType!.GetGenericArguments().Single());

        Assert.Equal(Sorted(notices), Sorted(projected));
    }

    private static Type[] Registered<TService>()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
        new ApplicationModule().ConfigureServices(services, configuration);
        new ProtocolModule().ConfigureServices(services, configuration);
        return [.. services.Where(descriptor => descriptor.ServiceType == typeof(TService))
            .Select(descriptor => descriptor.ImplementationType!)];
    }

    private static Type[] Declared(System.Reflection.Assembly assembly, Type contract) =>
        [.. assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false } && contract.IsAssignableFrom(type))];

    private static string[] Sorted(IEnumerable<Type> types) => [.. types.Select(type => type.FullName!).Order(StringComparer.Ordinal)];
}
