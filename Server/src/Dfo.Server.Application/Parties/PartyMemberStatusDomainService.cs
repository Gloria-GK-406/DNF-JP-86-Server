using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Parties;

namespace Dfo.Server.Application.Parties;

/// <summary>
/// Reads party UI values from the domains that own them.
/// </summary>
/// <remarks>
/// Revive coins are a character inventory virtual resource and fatigue belongs to its dedicated
/// service. Invitations, endpoints and realtime summaries use the character's current weakness.
/// </remarks>
internal sealed class PartyMemberStatusDomainService(
    ICharacterInventoryEntryDomainService inventories,
    ICharacterFatigueDomainService fatigue,
    IWeaknessDomainService weakness) : IPartyMemberStatusDomainService
{
    private const int ReviveCoinSlot = 1;
    private const int ReviveCoinItemId = 1;

    public async ValueTask<PartyInviteDisplayState> InvitationOfAsync(
        PartyCharacterSnapshot character,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(character);
        var inventory = await inventories.LoadAsync(
                character.AccountId, character.CharacterId, cancellationToken)
            .ConfigureAwait(false);
        var reviveCoins = inventory.VirtualResources.SingleOrDefault(
            value => value.SlotIndex == ReviveCoinSlot);
        if (reviveCoins is not null && reviveCoins.ItemId != ReviveCoinItemId)
        {
            throw new InvalidDataException(
                $"Party invitation found item {reviveCoins.ItemId} in revive-coin slot {ReviveCoinSlot}.");
        }

        var balance = await fatigue.BalanceOfAsync(character.CharacterId, cancellationToken)
            .ConfigureAwait(false);
        return new PartyInviteDisplayState(
            reviveCoins?.Value ?? 0,
            balance.Remaining,
            Stamina: CurrentWeaknessOf(character.CharacterId),
            AntiMagic: 0);
    }

    public byte CurrentWeaknessOf(CharacterId characterId) => weakness.For(characterId).Value;
}
