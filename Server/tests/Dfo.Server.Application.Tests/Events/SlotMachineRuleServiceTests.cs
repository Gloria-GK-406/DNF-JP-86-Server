using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Testing;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class SlotMachineRuleServiceTests
{
    [Fact]
    public async Task Frozen_period_keeps_its_rounds_when_server_defaults_change()
    {
        var configuration = SlotMachineEvent.Definition.InitialConfiguration;
        var original = Rules("7", new(0, 100, new(BusinessInventorySpace.Consumable, 0, 9)));
        var availability = await original.CheckAvailabilityAsync(configuration, prepareState: true, default);
        Assert.Null(availability.UnavailableReason);
        var frozen = Assert.IsType<System.Text.Json.JsonElement>(availability.StateToFreeze);

        var restarted = Rules("3", new(0, 100, new(BusinessInventorySpace.Consumable, 0, 9)));
        var active = configuration with { State = frozen };
        var loaded = Assert.IsType<SlotMachineRules>(restarted.ReadSeason(active));
        Assert.Equal(7, loaded.RoundsOn(new(2026, 12, 9), 0));
        Assert.Null(restarted.ReadSeason(configuration));
        var later = await restarted.CheckAvailabilityAsync(active, prepareState: false, default);
        Assert.Null(later.UnavailableReason);
        Assert.Null(later.StateToFreeze);
    }

    [Theory]
    [InlineData("invalid", BusinessInventorySpace.Consumable)]
    [InlineData("3", BusinessInventorySpace.VirtualResource)]
    public async Task Invalid_rules_or_unmailable_rewards_do_not_freeze_a_period(string rounds, BusinessInventorySpace space)
    {
        var result = await Rules(rounds, new(0, 100, new(space, 0, 9)))
            .CheckAvailabilityAsync(SlotMachineEvent.Definition.InitialConfiguration, prepareState: true, default);

        Assert.NotNull(result.UnavailableReason);
        Assert.Null(result.StateToFreeze);
    }

    private static SlotMachineRuleService Rules(string weekdayRounds, ItemPlacement placement)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["SlotMachine:WeekdayRounds"] = weekdayRounds }).Build();
        var items = TestRequired.Absent<IItemPlacementRuleService>((method, _) =>
            method.Name == nameof(IItemPlacementRuleService.PlacementForAsync) ? ValueTask.FromResult<ItemPlacement?>(placement) : null);
        return new(config.GetSection("SlotMachine"), items, TestRequired.Absent<IDungeonDefinitionSource>());
    }
}
