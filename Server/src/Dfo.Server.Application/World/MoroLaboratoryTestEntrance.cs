using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record MoroLaboratoryTestEntranceOptions(CharacterId? CharacterId);

internal sealed class MoroLaboratoryTestEntrance(MoroLaboratoryTestEntranceOptions options,
    MoroLaboratoryRuleService rules, IContentGate gate) : ISelectCharacterSpawnOverrideDomainService
{
    public async ValueTask<EntrySpawnState> ResolveAsync(SelectedSessionIdentity session, SelectCharacterResult prepared,
        CancellationToken ct)
    {
        var spawn = prepared.World.Channel.Spawn;
        if (session.CharacterId != options.CharacterId
            || !await gate.IsAvailableAsync(GatedContent.Dungeon(MoroLaboratory.DungeonId), prepared.World.PreparedAt, ct).ConfigureAwait(false))
            return spawn;

        return await rules.TestEntranceSpawnAsync(spawn, prepared.Character.Progression.Level, ct).ConfigureAwait(false);
    }
}
