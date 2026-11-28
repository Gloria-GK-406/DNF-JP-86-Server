using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Characters;

public sealed record DarkKnightComboExtensionReset(bool Accepted, CharacterSkillsEntryState? UpdatedSkills = null);

public interface ICharacterDarkKnightComboEditDomainService
{
    ValueTask<IReadOnlyList<DarkKnightComboSequence>?> MergeAsync(SelectedSessionIdentity session, byte pageIndex,
        IReadOnlyList<DarkKnightComboSequence> saved, IReadOnlyList<DarkKnightComboSequence> changes, CancellationToken ct);

    ValueTask<DarkKnightComboExtensionReset> ResetExtensionAsync(
        SelectedSessionIdentity session, byte pageIndex, CancellationToken ct);
}
