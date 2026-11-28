using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Persistence;

public sealed record CharacterNpcFavorState(int Points, byte GiftsUsed, long PeriodStartUtcTicks);

public interface ICharacterNpcFavorTable
{
    ValueTask<CharacterNpcFavorState?> ReadAsync(CharacterId character, int npcId, CancellationToken ct);
    ValueTask SaveAsync(CharacterId character, int npcId, CharacterNpcFavorState state, CancellationToken ct);
}
