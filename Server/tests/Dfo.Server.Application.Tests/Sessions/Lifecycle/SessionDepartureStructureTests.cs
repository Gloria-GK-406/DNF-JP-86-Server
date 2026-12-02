using System.Reflection;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Execution.Outbox;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Protocol;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.SessionDeparture;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

/// <summary>
/// RQ-004 / RQ-006 structure (AC-004, AC-006): participants are given no boundary, each order is defined once, and
/// the coordinator and the delivery depend on no feature.
/// </summary>
[Trait("Category", "Unit")]
public sealed class SessionDepartureStructureTests
{
    /// <summary>What a participant or its action may not hold: a way to open, join or settle a boundary, or to send.</summary>
    internal static readonly Type[] Boundaries =
    [
        typeof(ICommandWorkUnits),
        typeof(DomainTransactionScope),
        typeof(IDomainTransactionAccessor),
        typeof(IGameCommandOutbox),
        typeof(ICommandMessageOutbox),
        typeof(ICommandProjections),
        typeof(IOutboundOrdering),
        typeof(GameplayOutboxes),
    ];

    private static readonly Assembly[] Production =
    [
        typeof(ISessionDepartureParticipant).Assembly,
        typeof(SessionDepartureCoordinator).Assembly,
        typeof(ProtocolModule).Assembly,
    ];

    /// <remarks>
    /// <see cref="The_sweep_finds_participants_and_actions"/> keeps the query honest: it must find the test's own
    /// participants and actions, so an empty production sweep cannot pass for a clean one.
    /// </remarks>
    [Fact]
    public void Participants_and_their_actions_hold_no_transaction_work_unit_or_outbox()
    {
        var violations = Production.SelectMany(DepartureTypes).SelectMany(Violations).ToArray();

        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void The_sweep_finds_participants_and_actions()
    {
        var found = DepartureTypes(typeof(SessionDepartureStructureTests).Assembly).ToArray();

        Assert.Contains(typeof(Compliant), found);
        Assert.Contains(typeof(SessionDepartureCoordinatorTests.Step), found);
        Assert.Empty(Violations(typeof(Compliant)));
    }

    [Theory]
    [InlineData(typeof(TakesWorkUnits))]
    [InlineData(typeof(HoldsTheScope))]
    [InlineData(typeof(TakesTheAccessor))]
    [InlineData(typeof(TakesOutboxes))]
    [InlineData(typeof(TakesMessageOutbox))]
    [InlineData(typeof(TakesProjections))]
    [InlineData(typeof(TakesOrdering))]
    [InlineData(typeof(TakesLazyOutboxes))]
    [InlineData(typeof(InheritsTheScope))]
    public void A_participant_or_action_given_a_boundary_is_refused(Type counterexample)
    {
        Assert.Contains(counterexample, DepartureTypes(typeof(SessionDepartureStructureTests).Assembly));
        Assert.NotEmpty(Violations(counterexample));
    }

    [Fact]
    public void Each_order_is_defined_in_one_place()
    {
        var violations = Production.SelectMany(TableViolations).ToArray();

        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void A_second_table_is_refused()
    {
        Assert.Equal(
            [$"{nameof(SecondTables)}.{nameof(SecondTables.Slot)} defines a departure slot outside {nameof(SessionDepartureSlots)}",
                $"{nameof(SecondTables)}.{nameof(SecondTables.Segments)} defines a notice segment outside {nameof(SessionDepartureNoticeSegments)}"],
            TableViolations(typeof(SecondTables)));
    }

    /// <summary>
    /// Neither the coordinator nor the delivery knows any feature: a new departure step or notice changes their
    /// registrations, never their constructors.
    /// </summary>
    [Fact]
    public void The_coordinator_and_the_delivery_depend_on_no_feature()
    {
        Assert.Equal(
            [typeof(IEnumerable<ISessionDepartureParticipant>), typeof(DomainTransactionScope), typeof(ISelectedSessionDomainService),
                typeof(IOnlineCharacterRuntimeDomainService), typeof(ICharacterContainerDomainService), typeof(CharacterActivityStore),
                typeof(ISessionDepartureNoticeDelivery), typeof(SelectedSessionSafety), typeof(ILogger<SessionDepartureCoordinator>)],
            Parameters(typeof(SessionDepartureCoordinator)));
        Assert.Equal(
            [typeof(IEnumerable<ISessionDepartureNoticeProjection>), typeof(IOutboundOrdering)],
            Parameters(typeof(SessionDepartureNoticeDelivery)));
        Assert.Equal([typeof(SessionDepartureCoordinator)], Parameters(typeof(CommandSessionDeparture)));
    }

    private static Type[] Parameters(Type type) =>
        [.. Assert.Single(type.GetConstructors()).GetParameters().Select(parameter => parameter.ParameterType)];

    internal static IEnumerable<Type> DepartureTypes(Assembly assembly) =>
        Loadable(assembly).Where(type => type is { IsClass: true, IsAbstract: false }
            && (typeof(ISessionDepartureParticipant).IsAssignableFrom(type) || typeof(ISessionDepartureAction).IsAssignableFrom(type)));

    /// <summary>Every constructor parameter and instance field, up the class chain, that reaches a boundary.</summary>
    internal static IReadOnlyList<string> Violations(Type type)
    {
        var violations = new List<string>();
        foreach (var constructor in type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            foreach (var parameter in constructor.GetParameters())
                if (Reaches(parameter.ParameterType) is { } boundary)
                    violations.Add($"{type.Name}({parameter.ParameterType.Name} {parameter.Name}) reaches {boundary.Name}");
        for (var current = type; current is not null && current != typeof(object); current = current.BaseType)
            foreach (var field in current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (Reaches(field.FieldType) is { } boundary)
                    violations.Add($"{type.Name}.{field.Name} ({current.Name}) reaches {boundary.Name}");
        return violations;
    }

    /// <summary>The boundary a type is, or carries as an element or generic argument (a list, a lazy, a factory).</summary>
    private static Type? Reaches(Type type)
    {
        if (Boundaries.FirstOrDefault(boundary => boundary.IsAssignableFrom(type)) is { } direct) return direct;
        if (type.HasElementType) return Reaches(type.GetElementType()!);
        return type.IsGenericType ? type.GetGenericArguments().Select(Reaches).FirstOrDefault(found => found is not null) : null;
    }

    /// <summary>Static members holding a slot or a segment, outside the one table that defines them.</summary>
    private static IEnumerable<string> TableViolations(Assembly assembly) => Loadable(assembly).SelectMany(TableViolations);

    private static IReadOnlyList<string> TableViolations(Type type)
    {
        var violations = new List<string>();
        const BindingFlags statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var members = type.GetFields(statics).Where(field => !field.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)))
            .Select(field => (field.Name, Type: field.FieldType))
            .Concat(type.GetProperties(statics).Select(property => (property.Name, Type: property.PropertyType)));
        foreach (var (name, memberType) in members)
        {
            if (type != typeof(SessionDepartureSlots) && Carries(memberType, typeof(SessionDepartureSlot)))
                violations.Add($"{type.Name}.{name} defines a departure slot outside {nameof(SessionDepartureSlots)}");
            if (type != typeof(SessionDepartureNoticeSegments) && Carries(memberType, typeof(SessionDepartureNoticeSegment)))
                violations.Add($"{type.Name}.{name} defines a notice segment outside {nameof(SessionDepartureNoticeSegments)}");
        }
        return violations;
    }

    private static bool Carries(Type type, Type item) =>
        type == item || (type.HasElementType && Carries(type.GetElementType()!, item))
        || (type.IsGenericType && type.GetGenericArguments().Any(argument => Carries(argument, item)));

    private static IEnumerable<Type> Loadable(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException partial) { return partial.Types.OfType<Type>(); }
    }

    private abstract class Sample : ISessionDepartureParticipant
    {
        public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralRuntime;

        public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken) =>
            ValueTask.FromResult<ISessionDepartureAction?>(null);
    }

    private abstract class SampleAction : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    /// <summary>A participant reaching the world only through a domain service, as every participant should.</summary>
    private sealed class Compliant(ISelectedSessionDomainService sessions) : Sample
    {
        public override string ToString() => sessions.ToString()!;
    }

    private sealed class TakesWorkUnits(ICommandWorkUnits units) : Sample
    {
        public override string ToString() => units.ToString()!;
    }

    private sealed class HoldsTheScope : SampleAction
    {
        private readonly DomainTransactionScope? scope = null;

        public override string ToString() => scope?.ToString() ?? string.Empty;
    }

    private sealed class TakesTheAccessor(IDomainTransactionAccessor accessor) : SampleAction
    {
        public override string ToString() => accessor.ToString()!;
    }

    private sealed class TakesOutboxes(IEnumerable<IGameCommandOutbox> outboxes) : Sample
    {
        public override string ToString() => outboxes.ToString()!;
    }

    private sealed class TakesMessageOutbox(ICommandMessageOutbox outbox) : SampleAction
    {
        public override string ToString() => outbox.ToString()!;
    }

    private sealed class TakesProjections(ICommandProjections projections) : Sample
    {
        public override string ToString() => projections.ToString()!;
    }

    private sealed class TakesOrdering(IOutboundOrdering ordering) : SampleAction
    {
        public override string ToString() => ordering.ToString()!;
    }

    private sealed class TakesLazyOutboxes(Lazy<GameplayOutboxes> outboxes) : Sample
    {
        public override string ToString() => outboxes.ToString()!;
    }

    private abstract class ScopedBase(DomainTransactionScope scope) : Sample
    {
        public override string ToString() => scope.ToString()!;
    }

    /// <summary>Holds the boundary in a base class and only passes it on itself.</summary>
    private sealed class InheritsTheScope(DomainTransactionScope scope) : ScopedBase(scope);

    private static class SecondTables
    {
        public static SessionDepartureSlot Slot { get; } = new("Stray", SessionDepartureTransaction.Durable);

        public static IReadOnlyList<SessionDepartureNoticeSegment> Segments { get; } = [new("Stray")];
    }
}
