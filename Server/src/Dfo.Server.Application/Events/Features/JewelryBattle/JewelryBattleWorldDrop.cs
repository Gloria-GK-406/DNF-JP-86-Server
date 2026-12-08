using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class JewelryBattleWorldDrop(JewelryBattleRuleService rules, IEventManagementDomainService events,
    ICharacterDomainService characters, TimeProvider clock) : IWorldDropContribution
{
    public async ValueTask<IReadOnlyList<RolledDrop>> DrawAsync(MonsterDropRequest request, CancellationToken ct)
    {
        var context = request.Context;
        if (!rules.CanDropFragment(context)
            || !await events.IsOpenAsync<JewelryBattleEvent>(clock.GetUtcNow(), ct).ConfigureAwait(false)
            || await characters.Get(context.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } leader)
            return [];

        return await rules.DrawFragmentsAsync(context, leader.Level, ct).ConfigureAwait(false);
    }
}
