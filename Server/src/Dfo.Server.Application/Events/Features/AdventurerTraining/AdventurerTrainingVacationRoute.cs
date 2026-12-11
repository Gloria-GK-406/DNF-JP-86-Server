using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

/// <summary>The vacation dungeon is entered only from the training house, as the activity's own run.</summary>
internal sealed class AdventurerTrainingVacationRoute(IAdventurerTrainingDomainService training) : IDungeonEntryRoute
{
    public int DungeonId => IAdventurerTrainingDomainService.VacationDungeon;

    public DungeonEntryIntent? AuthorizeTownSelection(TownAreaKey? standing, DungeonEntryIntent? selection) =>
        AdventurerTrainingRuleService.AuthorizeVacationSelection(selection, standing);

    public ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext entry, CancellationToken ct) =>
        training.EnterVacationAsync(entry, ct);
}
