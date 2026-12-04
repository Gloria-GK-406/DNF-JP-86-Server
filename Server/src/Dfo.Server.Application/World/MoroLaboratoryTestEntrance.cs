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
        if (session.CharacterId != character.Id || spawn.IsTransient || prepared.Character.Progression.Level < 30
            || !await events.IsOpenAsync<MoroLaboratoryEvent>(prepared.World.PreparedAt, ct).ConfigureAwait(false))
            return spawn;

        // Use the existing Underfoot gate so the character remains in its ordinary town.
        var gate = new CharacterPositionState(2, 68, 1110, 220, spawn.Direction);
        if (!await rules.IsGateAsync(gate, ct).ConfigureAwait(false)) return spawn;
        return spawn with
        {
            TownId = gate.TownId, AreaId = gate.AreaId, X = gate.X, Y = gate.Y,
            SharesTownPresence = true, AnnounceAreaOnEntry = true,
        };
    }
}
