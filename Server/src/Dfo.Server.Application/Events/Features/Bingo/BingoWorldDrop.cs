using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class BingoWorldDrop(BingoNativeSettings native, ManagedEventConfigurationDomainService configurations,
    ICharacterDomainService characters, BingoRuleService rules, TimeProvider clock) : IWorldDropContribution
{
    public async ValueTask<IReadOnlyList<RolledDrop>> DrawAsync(MonsterDropRequest request, CancellationToken ct)
    {
        var context = request.Context;
        if (!native.Enabled || !rules.CanDrawBox(context)
            || configurations.Find(BingoEvent.Definition.EventId) is not { } activity)
            return [];

        var configuration = await configurations.ReadAsync(activity.Definition, ct).ConfigureAwait(false);
        if (!await configurations.IsOpenAsync(activity, configuration, clock.GetUtcNow(), ct).ConfigureAwait(false)
            || await characters.Get(context.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } leader)
            return [];

        return await rules.RollBoxesAsync(context, configuration, leader.Level, ct).ConfigureAwait(false);
    }
}
