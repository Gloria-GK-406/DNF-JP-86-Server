using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Characters;

internal sealed class AccountStrikerSkillQueryDomainService(
    ICharacterRosterDomainService rosters,
    ICharacterSkillStateDomainService skills) : IAccountStrikerSkillQueryDomainService
{
    public async ValueTask<AccountStrikerSkillPage?> ReadAsync(
        AccountId account, CharacterId requester, ushort rosterPosition, CancellationToken ct)
    {
        // The client carries the position in the unfiltered account roster even though its UI
        // displays a filtered list of candidates.
        var roster = await rosters.GetAccountRosterAsync(account, ct).ConfigureAwait(false);
        if (rosterPosition >= roster.Characters.Count)
            return null;

        var candidate = roster.Characters[rosterPosition];
        if (candidate.CharacterId == requester)
            return null;

        var facts = await skills.ReadAsync(candidate.CharacterId, ct).ConfigureAwait(false);
        if (facts is null)
            return null;

        var builds = await skills.BuildsAsync(candidate.CharacterId, ct).ConfigureAwait(false);
        var page = facts.Pages.SingleOrDefault(page => page.PageIndex == builds.Active.Value);
        return page is null ? null : new(facts.Career, page.Skills);
    }
}
