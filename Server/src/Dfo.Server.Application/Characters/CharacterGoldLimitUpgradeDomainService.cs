using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Characters;

internal sealed class CharacterGoldLimitUpgradeDomainService(
    ICharacterDomainService characters,
    ICharacterGoldLimitTable limits,
    IGoldLimitRuleService rules,
    IDomainTransactionAccessor transactions) : ICharacterGoldLimitUpgradeDomainService
{
    public async ValueTask<GoldLimitUpgradeResult> UpgradeAsync(CharacterId characterId, byte tier, CancellationToken ct)
    {
        if (transactions.Current is not { IsReadOnly: false })
            throw new InvalidOperationException("Gold limit upgrades require a write transaction.");

        var character = characters.Get(characterId);
        if (await character.ProgressAsync(ct).ConfigureAwait(false) is not { } progress
            || await limits.FindAsync(characterId, ct).ConfigureAwait(false) is not { } current
            || rules.OfferFor(progress.Level, current.CarryLimit, current.AuctionLimit, tier) is not { } offer)
            return new(GoldLimitUpgradeStatus.NotAllowed);

        if (await character.TrySpendGoldAsync(offer.GoldCost, ct).ConfigureAwait(false) is not { } gold)
            return new(GoldLimitUpgradeStatus.InsufficientGold);

        if (!await limits.TryRaiseAsync(characterId, offer.Limit, ct).ConfigureAwait(false))
            throw new InvalidOperationException($"Gold limits disappeared for character {characterId.Value}.");

        return new(GoldLimitUpgradeStatus.Upgraded, tier, gold);
    }
}
