using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Accounts;

namespace Dfo.Server.Application.Characters;

internal sealed class CharacterSlotDomainService(IAccountTable accounts, ICharacterCreationRuleService rules)
{
    private const int MaximumSlots = 40;

    public async ValueTask<ushort> LimitAsync(AccountId account, CancellationToken token) =>
        checked((ushort)(rules.AccountSlotLimit + await accounts.ExtraCharacterSlotsAsync(account, token).ConfigureAwait(false)));

    public async ValueTask<int?> PlanAsync(AccountId account, int count, CancellationToken token)
    {
        var extra = await accounts.ExtraCharacterSlotsAsync(account, token).ConfigureAwait(false);
        return count > 0 && count <= MaximumSlots - rules.AccountSlotLimit - extra ? extra : null;
    }

    public async ValueTask ExpandAsync(AccountId account, int expected, int count, CancellationToken token)
    {
        if (await accounts.TrySetExtraCharacterSlotsAsync(account, expected, expected + count, token).ConfigureAwait(false) != 1)
            throw new InvalidOperationException("Character capacity changed during purchase.");
    }
}
