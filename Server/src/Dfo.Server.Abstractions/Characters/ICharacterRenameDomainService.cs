using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Characters;

public enum CharacterRenameStatus { Renamed, Unavailable, NameTaken, InvalidLength, InvalidCharacters }
public enum CharacterRenameCardStatus { Activated, Unavailable, OutsideTown, MarriageInProgress }

public sealed record CharacterRenameCardActivation(CharacterRenameCardStatus Status, ItemSnapshot? Remaining = null);

public interface ICharacterRenameDomainService
{
    ValueTask<CharacterRenameCardActivation> ActivateAsync(SelectedSessionIdentity session, BusinessSlot slot, CancellationToken ct);
    ValueTask<bool> CanPurchaseMallCardAsync(SelectedSessionIdentity session, int level, DateTimeOffset at, CancellationToken ct);
    ValueTask<CharacterRenameSource> SourceAsync(AccountId account, CharacterSummary character, CancellationToken ct);
    ValueTask<bool> IsNameReservedAsync(byte[] name, CancellationToken ct);
    ValueTask<CharacterRenameStatus> RenameAsync(AccountId account, byte rosterPosition, byte[] oldName, byte[] newName, CancellationToken ct);
}

public interface ICharacterRenameDomainStore
{
    ValueTask<bool> HasPendingAsync(CharacterId character, CancellationToken ct);
    ValueTask<bool> TrySetPendingAsync(CharacterId character, BusinessSlot source, int itemId, CancellationToken ct);
    ValueTask ClearPendingAsync(CharacterId character, CancellationToken ct);
    ValueTask<bool> ChangedSinceAsync(CharacterId character, long since, CancellationToken ct);
    ValueTask<bool> IsNameReservedAsync(byte[] name, long since, CancellationToken ct);
    ValueTask<bool> TryChangeNameAsync(AccountId account, CharacterId character, byte[] oldName, byte[] newName,
        string displayName, CancellationToken ct);
    ValueTask RecordAsync(CharacterId character, byte[] oldName, long changedAt, bool reserveOldName, CancellationToken ct);
}
