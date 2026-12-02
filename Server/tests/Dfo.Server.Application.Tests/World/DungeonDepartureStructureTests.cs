using System.Reflection;
using System.Text.RegularExpressions;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Execution.Outbox;
using Dfo.Server.Application.Tests.Sessions.Lifecycle;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Protocol;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.CardReward;
using Dfo.Server.Protocol.Game.CharacterBuffs;
using Dfo.Server.Protocol.Game.Dungeons;
using Dfo.Server.Protocol.Game.Dungeons.Departure;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Tests.World;

/// <summary>
/// RQ-003 / RQ-004 structure (AC-003, AC-004): dungeon departure participants are given no boundary, the slot order
/// is defined once, and the coordinator depends on no finish.
/// </summary>
/// <remarks>
/// The boundary list and the reachability rule are the session departure's (<see cref="SessionDepartureStructureTests"/>):
/// both departures forbid their participants the same things.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class DungeonDepartureStructureTests
{
    private static readonly Assembly[] Production =
    [
        typeof(IDungeonDepartureTrigger).Assembly,
        typeof(DomainTransactionScope).Assembly,
        typeof(ProtocolModule).Assembly,
    ];

    /// <remarks>
    /// <see cref="The_sweep_finds_the_production_participants_and_the_tests_own"/> keeps the query honest: an empty
    /// sweep cannot pass for a clean one.
    /// </remarks>
    [Fact]
    public void Participants_hold_no_transaction_work_unit_or_outbox()
    {
        var violations = Production.SelectMany(DepartureTypes).SelectMany(SessionDepartureStructureTests.Violations).ToArray();

        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }

    /// <summary>
    /// RQ-002: the three shared finishes are reached only through their participants, so no departure path can add
    /// one beside the trigger. Removing a run's frozen audience and building a departure's buff clear are allowed
    /// nowhere else; the card control may be taken only by the card producer, its participant, and the card and
    /// settlement handlers that schedule or cancel presentation outside any departure.
    /// </summary>
    [Fact]
    public void Only_the_participants_reach_the_shared_finishes()
    {
        var source = Path.Combine(Repository(), "Server", "src");
        var violations = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories))
        {
            var path = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (path.Contains("/bin/", StringComparison.Ordinal) || path.Contains("/obj/", StringComparison.Ordinal))
                continue;
            var text = File.ReadAllText(file);
            foreach (var (name, pattern, allowed) in Finishes)
            {
                if (!pattern.IsMatch(text)) continue;
                seen.Add(name);
                if (!allowed.Contains(path)) violations.Add($"{path} reaches {name} outside its participant");
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
        // The sweep must find each finish where it lives, or a renamed call would pass for a clean tree.
        Assert.Equal(Finishes.Select(finish => finish.Name).Order(), seen.Order());
    }

    private static readonly (string Name, Regex Pattern, string[] Allowed)[] Finishes =
    [
        ("the delivery registry removal", new(@"\.RemoveParticipant\s*\(", RegexOptions.Compiled),
            ["Dfo.Server.Protocol/Game/Dungeons/DungeonDeliveryDepartureParticipant.cs"]),
        ("the departure buff clear", new(@"\bClearFrames\s*\(", RegexOptions.Compiled),
            ["Dfo.Server.Protocol/Game/CharacterBuffs/DungeonBuffDepartureParticipant.cs",
                "Dfo.Server.Protocol/Game/CharacterBuffs/DungeonBuffProjection.cs"]),
        ("the card presentation control", new(@"\bIDungeonCardPresentationControl\b", RegexOptions.Compiled),
            ["Dfo.Server.Abstractions/World/IDungeonCardPresentationControl.cs",
                "Dfo.Server.Protocol/Game/CardReward/CardRewardRegistration.cs",
                "Dfo.Server.Protocol/Game/CardReward/DungeonCardPresentationCoordinator.cs",
                "Dfo.Server.Protocol/Game/CardReward/DungeonCardDepartureParticipant.cs",
                "Dfo.Server.Protocol/Game/CardReward/GameCardCommandHandler.cs",
                "Dfo.Server.Protocol/Game/DungeonClear/GameSetPlayResultCommandHandler.cs"]),
    ];

    private static string Repository()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (Directory.Exists(Path.Combine(directory.FullName, "Server", "src"))) return directory.FullName;
        throw new DirectoryNotFoundException("The finish sweep requires the repository checkout.");
    }

    [Fact]
    public void The_sweep_finds_the_production_participants_and_the_tests_own()
    {
        var production = Production.SelectMany(DepartureTypes).ToArray();
        Assert.Contains(typeof(DungeonBuffDepartureParticipant), production);
        Assert.Contains(typeof(DungeonCardDepartureParticipant), production);
        Assert.Contains(typeof(DungeonDeliveryDepartureParticipant), production);

        var own = DepartureTypes(typeof(DungeonDepartureStructureTests).Assembly).ToArray();
        Assert.Contains(typeof(Compliant), own);
        Assert.Contains(typeof(Compliant.Step), own);
        Assert.Empty(SessionDepartureStructureTests.Violations(typeof(Compliant)));
        Assert.Empty(SessionDepartureStructureTests.Violations(typeof(Compliant.Step)));
    }

    [Theory]
    [InlineData(typeof(TakesWorkUnits))]
    [InlineData(typeof(TakesTheScope))]
    [InlineData(typeof(TakesTheAccessor))]
    [InlineData(typeof(TakesTheOutbox))]
    [InlineData(typeof(TakesMessageOutbox))]
    [InlineData(typeof(TakesProjections))]
    [InlineData(typeof(TakesLazyOutboxes))]
    [InlineData(typeof(Compliant.LeakyStep))]
    public void A_participant_or_its_step_given_a_boundary_is_refused(Type counterexample)
    {
        Assert.Contains(counterexample, DepartureTypes(typeof(DungeonDepartureStructureTests).Assembly));
        Assert.NotEmpty(SessionDepartureStructureTests.Violations(counterexample));
    }

    [Fact]
    public void The_slot_order_is_defined_in_one_place()
    {
        var violations = Production.SelectMany(Loadable).SelectMany(TableViolations).ToArray();

        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void A_second_table_is_refused()
    {
        Assert.Equal(
            [$"{nameof(SecondTable)}.{nameof(SecondTable.Slot)} defines a dungeon departure slot outside {nameof(DungeonDepartureSlots)}",
                $"{nameof(SecondTable)}.{nameof(SecondTable.Order)} defines a dungeon departure slot outside {nameof(DungeonDepartureSlots)}"],
            TableViolations(typeof(SecondTable)));
    }

    /// <summary>A new finish changes the registrations, never the coordinator's constructor.</summary>
    [Fact]
    public void The_coordinator_depends_on_no_finish()
    {
        Assert.Equal(
            [typeof(IEnumerable<IDungeonDepartureParticipant>), typeof(IGameCommandOutbox), typeof(ILogger<DungeonDepartureCoordinator>)],
            Assert.Single(typeof(DungeonDepartureCoordinator).GetConstructors())
                .GetParameters().Select(parameter => parameter.ParameterType));
    }

    /// <summary>Every participant, and every type nested in one: the steps a participant may delegate to.</summary>
    private static IEnumerable<Type> DepartureTypes(Assembly assembly)
    {
        var participants = Loadable(assembly)
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IDungeonDepartureParticipant).IsAssignableFrom(type))
            .ToHashSet();
        return Loadable(assembly).Where(type => type.IsClass && !type.IsAbstract
            && (participants.Contains(type) || DeclaredIn(type, participants)));
    }

    private static bool DeclaredIn(Type type, IReadOnlySet<Type> participants)
    {
        for (var outer = type.DeclaringType; outer is not null; outer = outer.DeclaringType)
            if (participants.Contains(outer)) return true;
        return false;
    }

    /// <summary>Static members holding a slot, outside the one table that defines them.</summary>
    private static IReadOnlyList<string> TableViolations(Type type)
    {
        if (type == typeof(DungeonDepartureSlots)) return [];
        const BindingFlags statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        return type.GetFields(statics)
            .Where(field => !field.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)))
            .Select(field => (field.Name, Type: field.FieldType))
            .Concat(type.GetProperties(statics).Select(property => (property.Name, Type: property.PropertyType)))
            .Where(member => Carries(member.Type))
            .Select(member => $"{type.Name}.{member.Name} defines a dungeon departure slot outside {nameof(DungeonDepartureSlots)}")
            .ToArray();
    }

    private static bool Carries(Type type) =>
        type == typeof(DungeonDepartureSlot) || (type.HasElementType && Carries(type.GetElementType()!))
        || (type.IsGenericType && type.GetGenericArguments().Any(Carries));

    private static IEnumerable<Type> Loadable(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException partial) { return partial.Types.OfType<Type>(); }
    }

    private abstract class Sample : IDungeonDepartureParticipant
    {
        public DungeonDepartureSlot Slot => DungeonDepartureSlots.General;

        public ValueTask DepartAsync(DungeonDeparture departure, IDungeonDepartureContext context, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;
    }

    /// <summary>A participant reaching the world only through a domain service, as every participant should.</summary>
    private sealed class Compliant(ISelectedSessionDomainService sessions) : Sample
    {
        public override string ToString() => sessions.ToString()!;

        /// <summary>A step the participant delegates to; swept with it.</summary>
        internal sealed class Step(DungeonRunDeliveryRegistry registry)
        {
            public override string ToString() => registry.ToString()!;
        }

        /// <summary>A step that smuggles the outbox past its participant.</summary>
        internal sealed class LeakyStep(IGameCommandOutbox outbox)
        {
            public override string ToString() => outbox.ToString()!;
        }
    }

    private sealed class TakesWorkUnits(ICommandWorkUnits units) : Sample
    {
        public override string ToString() => units.ToString()!;
    }

    private sealed class TakesTheScope : Sample
    {
        private readonly DomainTransactionScope? scope = null;

        public override string ToString() => scope?.ToString() ?? string.Empty;
    }

    private sealed class TakesTheAccessor(IDomainTransactionAccessor accessor) : Sample
    {
        public override string ToString() => accessor.ToString()!;
    }

    private sealed class TakesTheOutbox(IGameCommandOutbox outbox) : Sample
    {
        public override string ToString() => outbox.ToString()!;
    }

    private sealed class TakesMessageOutbox(ICommandMessageOutbox outbox) : Sample
    {
        public override string ToString() => outbox.ToString()!;
    }

    private sealed class TakesProjections(ICommandProjections projections) : Sample
    {
        public override string ToString() => projections.ToString()!;
    }

    private sealed class TakesLazyOutboxes(Lazy<GameplayOutboxes> outboxes) : Sample
    {
        public override string ToString() => outboxes.ToString()!;
    }

    private static class SecondTable
    {
        public static DungeonDepartureSlot Slot { get; } = new("Stray");

        public static IReadOnlyList<DungeonDepartureSlot> Order { get; } = [Slot];
    }
}
