using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Characters;

public sealed record AccountStrikerSelectionResult(bool Accepted, AccountCharacterRelationEntryState? Relation)
{
    public static AccountStrikerSelectionResult Refused { get; } = new(false, null);
    public static AccountStrikerSelectionResult Cleared { get; } = new(true, null);
}

public interface IAccountStrikerSelectionDomainService
{
    ValueTask<AccountStrikerSelectionResult> ChooseAsync(
        AccountId account, CharacterId owner, byte rosterPosition, ushort skillId, DateTimeOffset preparedAt,
        CancellationToken ct);

    ValueTask<AccountEntryState> CompleteEntryAsync(
        AccountCharacterRoster roster, CharacterId owner, AccountEntryState account, DateTimeOffset preparedAt,
        CancellationToken ct);
}
