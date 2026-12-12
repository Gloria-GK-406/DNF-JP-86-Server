using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests;

[Trait("Category", "Unit")]
public sealed class ManagedEventRegistrationTests
{
    [Fact]
    public void Duplicate_ID_fails_production_host_build()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            ProductionComposition.Build(services => services.AddManagedEvent<DuplicateId>()));

        Assert.Contains("Duplicate managed event ID 7", error.Message);
        Assert.Contains("'drop-rate'", error.Message);
        Assert.Contains("'fixture-id-conflict'", error.Message);
    }

    [Fact]
    public async Task An_unregistered_declaration_cannot_query_a_registered_event_with_the_same_ID()
    {
        using var host = ProductionComposition.Build();
        var events = host.Provider.GetRequiredService<IEventManagementDomainService>();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await events.IsOpenAsync<DuplicateId>(DateTimeOffset.UnixEpoch, default));

        Assert.Contains(nameof(DuplicateId), error.Message);
        Assert.Contains("not registered", error.Message);
    }

    [Fact]
    public void Duplicate_type_key_fails_production_host_build()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            ProductionComposition.Build(services => services.AddManagedEvent<DuplicateTypeKey>()));

        Assert.Contains("Duplicate managed event type key 'weekly-attendance'", error.Message);
        Assert.Contains("2208", error.Message);
        Assert.Contains("1999999", error.Message);
    }

    [Fact]
    public void Incomplete_declaration_fails_production_host_build()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            ProductionComposition.Build(services => services.AddManagedEvent<Incomplete>()));

        Assert.Contains("Incomplete managed event declaration", error.Message);
        Assert.Contains(nameof(Incomplete), error.Message);
    }

    [Fact]
    public void Duplicate_scheduled_dungeon_order_fails_production_host_build() =>
        AssertDuplicateOrder<DuplicateDungeonOrder>("scheduled dungeon", "southern-dale-entrance");

    [Fact]
    public void Duplicate_scheduled_activity_order_fails_production_host_build() =>
        AssertDuplicateOrder<DuplicateActivityOrder>("scheduled activity", "guardian-altar-entrance");

    [Fact]
    public void Duplicate_scheduled_quest_order_fails_production_host_build() =>
        AssertDuplicateOrder<DuplicateQuestOrder>("scheduled quest", "southern-dale-entrance");

    private static void AssertDuplicateOrder<T>(string frameKind, string registered)
        where T : class, IManagedEventDeclaration
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            ProductionComposition.Build(services => services.AddManagedEvent<T>()));

        Assert.Contains($"Duplicate managed event {frameKind} order 10", error.Message);
        Assert.Contains($"'{registered}'", error.Message);
        Assert.Contains("'fixture-order-conflict'", error.Message);
    }

    private static EventConfiguration Initial { get; } = new(0, "initial", false, "fixture", "fixture", "", "", "", null, null);

    private sealed class DuplicateId : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = new(7, "fixture-id-conflict", Initial, false);
    }

    private sealed class DuplicateTypeKey : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = new(1_999_999, "weekly-attendance", Initial, false);
    }

    private sealed class DuplicateDungeonOrder : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } =
            OrderConflict(new() { DungeonOrder = 10 });
    }

    private sealed class DuplicateActivityOrder : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } =
            OrderConflict(new() { Activities = new(10, [(4, 99)]) });
    }

    private sealed class DuplicateQuestOrder : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } =
            OrderConflict(new() { QuestOrder = 10 });
    }

    private static ManagedEventDefinition OrderConflict(ManagedEventScheduledTargets targets) =>
        new(1_999_999, "fixture-order-conflict", Initial, false)
        {
            ScheduledTargets = targets,
            ControlledContent = new() { Dungeons = [9999], Quests = [9999] },
        };

    private sealed class Incomplete : IManagedEventDeclaration
    {
        public static ManagedEventDefinition Definition { get; } = new(1_999_999, "", Initial, false);
    }
}
