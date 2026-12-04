using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record MoroLaboratoryTestCharacter(CharacterId Id);

internal sealed class MoroLaboratoryTestEntrance(MoroLaboratoryTestCharacter character,
    MoroLaboratoryRuleService rules, IEventManagementDomainService events)
{
    internal async ValueTask<EntrySpawnState> ResolveAsync(SelectedSessionIdentity session, SelectCharacterResult prepared,
        CancellationToken ct)
    {
        var spawn = prepared.World.Channel.Spawn;
        if (session.CharacterId != character.Id
            || !await events.IsOpenAsync<MoroLaboratoryEvent>(prepared.World.PreparedAt, ct).ConfigureAwait(false))
            return spawn;

        return await rules.TestEntranceSpawnAsync(spawn, prepared.Character.Progression.Level, ct).ConfigureAwait(false);
    }
}
