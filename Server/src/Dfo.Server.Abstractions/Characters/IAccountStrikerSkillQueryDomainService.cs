using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Characters;

public sealed record AccountStrikerSkillPage(CharacterCareer Career, IReadOnlyList<CharacterSkillState> Skills);

public interface IAccountStrikerSkillQueryDomainService
{
    ValueTask<AccountStrikerSkillPage?> ReadAsync(
        AccountId account, CharacterId requester, ushort rosterPosition, CancellationToken ct);
}
