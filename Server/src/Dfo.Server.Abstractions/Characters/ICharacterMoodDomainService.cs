using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Characters;

public enum CharacterMoodChange
{
    Applied,
    Undefined,
    Unavailable,
}

public interface ICharacterMoodDomainService
{
    ValueTask<CharacterMoodChange> SetAsync(SelectedSessionIdentity session, ushort mood, CancellationToken ct);
}
