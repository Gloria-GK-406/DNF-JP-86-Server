using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Characters;

internal sealed class CharacterMoodRuleService(ICharacterMoodContentSource content)
{
    public CharacterMoodChange SelectionOf(ushort mood)
    {
        if (!content.Definitions.TryGetValue(mood, out var definition))
            return CharacterMoodChange.Undefined;

        // A21's ordinary list provides neutral (0) and directly selectable (1) types.
        // The special list and achievement-locked entries need their own eligibility facts.
        return !definition.Special && definition.Type is 0 or 1
            ? CharacterMoodChange.Applied
            : CharacterMoodChange.Unavailable;
    }
}

internal sealed class CharacterMoodDomainService(ISelectedSessionDomainService sessions,
    IOnlineCharacterRuntimeDomainService runtime, ICharacterConditionTable conditions, CharacterMoodRuleService rules)
    : ICharacterMoodDomainService
{
    public async ValueTask<CharacterMoodChange> SetAsync(SelectedSessionIdentity session, ushort mood, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session) || runtime.StandingOf(session) is null)
            return CharacterMoodChange.Unavailable;

        var result = rules.SelectionOf(mood);
        if (result == CharacterMoodChange.Applied)
            await conditions.SaveMoodAsync(session.CharacterId, mood, ct).ConfigureAwait(false);

        return result;
    }
}
