using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Persistence;

public sealed record CharacterNpcFavorState(int Points, byte GiftsUsed, long PeriodStartUtcTicks);

public sealed record CharacterNpcFavorRecord(int NpcId, CharacterNpcFavorState State, IReadOnlyList<NpcDyeColor> Colors);

public interface ICharacterNpcFavorTable
{
    ValueTask<CharacterNpcFavorState?> ReadAsync(CharacterId character, int npcId, CancellationToken ct);
    ValueTask<IReadOnlyList<CharacterNpcFavorRecord>> ReadAllAsync(CharacterId character, CancellationToken ct);
    ValueTask SaveAsync(CharacterId character, int npcId, CharacterNpcFavorState state, CancellationToken ct);
    ValueTask SaveDyeAsync(CharacterId character, int npcId, IReadOnlyList<NpcDyeColor> colors, CancellationToken ct);
}
