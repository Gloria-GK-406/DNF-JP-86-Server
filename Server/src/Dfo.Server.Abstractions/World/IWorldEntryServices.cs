using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

/// <summary>
/// Resolves a character's entry content and the current quest offers it carries.
/// </summary>
public interface IWorldContentEntryDomainService
{
    ValueTask<WorldContentEntryState> LoadAsync(
        WorldContentSubject subject,
        CancellationToken cancellationToken);
}
