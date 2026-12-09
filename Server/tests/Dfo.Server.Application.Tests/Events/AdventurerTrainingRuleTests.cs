using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class AdventurerTrainingRuleTests
{
    [Theory]
    [InlineData(4, 12, 1)] // final hobby raises mood to 7
    [InlineData(3, 12, 2)] // final hobby raises mood to 6
    [InlineData(10, 1, 0)] // final hobby ties the work slot; rest wins
    public void Final_hobby_determines_the_ending_from_post_action_affinity_and_mood(int mood, ushort career, byte expectedEnding)
    {
        var rules = new AdventurerTrainingRuleService(new ConfigurationBuilder().Build().GetSection("AdventurerTraining"),
            TestRequired.Absent<IDungeonDefinitionSource>(), TestRequired.Absent<IItemPlacementRuleService>());
        var state = new AdventurerTrainingProgress("second", Experience: 2409, Mood: mood, Points: 1, Completions: 1);
        state.Affinity[1] = career;
        state.Endings[20] = "first";
        var plan = rules.PlanAction(state, new(AdventurerTrainingAction.Hobby), 1).GetValueOrDefault();
        Assert.Equal(1, plan.CoinCost);
        Assert.Equal(2412, plan.Next.Experience);
        Assert.Equal(0, plan.Next.Points);
        var ending = AdventurerTrainingRuleService.FinishRound(19, plan.Next).GetValueOrDefault();
        Assert.Equal(expectedEnding, ending.Ending);
        Assert.Equal(2, ending.Next.Completions);
        Assert.Equal("first", ending.Next.Endings[20]);
        Assert.Equal("second", ending.Next.Endings[expectedEnding]);
        Assert.Null(AdventurerTrainingRuleService.FinishRound(20, ending.Next));
    }

    [Fact]
    public void Vacation_selection_uses_actual_town_instead_of_a_previous_origin()
    {
        var house = new TownAreaKey(1, IAdventurerTrainingDomainService.ActivityTown, 1);
        var normalTown = new TownAreaKey(1, 2, 0);
        Assert.Null(AdventurerTrainingRuleService.AuthorizeVacationSelection(null, normalTown));
        var directed = AdventurerTrainingRuleService.AuthorizeVacationSelection(null, house).GetValueOrDefault();
        Assert.Equal(DungeonEntryIntentKind.Directed, directed.Kind);
        Assert.Equal(house, directed.SelectionOrigin);
        Assert.Equal(directed, AdventurerTrainingRuleService.AuthorizeVacationSelection(directed, normalTown));
    }
}
