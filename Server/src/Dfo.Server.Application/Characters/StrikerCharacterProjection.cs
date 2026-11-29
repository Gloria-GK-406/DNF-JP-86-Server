using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Characters;

internal sealed class StrikerCharacterProjection(
    ICharacterRosterDomainService rosters, ICharacterSkillStateDomainService skills,
    ICharacterEntryStateDomainService entries, ICharacterInventoryEntryDomainService inventories,
    ICharacterEntryPreparationRuleService preparationRules, ICharacterAppearanceRuleService appearance)
{
    public async ValueTask<CharacterSkillPageState?> ReadActivePageAsync(CharacterId character, CancellationToken ct)
    {
        var facts = await skills.ReadAsync(character, ct).ConfigureAwait(false);
        if (facts is null)
            return null;

        var builds = await skills.BuildsAsync(character, ct).ConfigureAwait(false);
        return facts.Pages.SingleOrDefault(page => page.PageIndex == builds.Active.Value);
    }

    public async ValueTask<AccountSupportCharacterEntryState> BuildAsync(AccountId account, CharacterSummary candidate,
        CharacterSkillPageState active, IReadOnlyList<int> defaultAvatars, DateTimeOffset preparedAt, CancellationToken ct)
    {
        var support = await rosters.LoadForSelectionAsync(account, candidate.SlotIndex, ct).ConfigureAwait(false);
        var entry = await entries.LoadAsync(account, candidate.CharacterId, ct).ConfigureAwait(false);
        var inventory = await inventories.ReadCurrentAsync(account, candidate.CharacterId, ct).ConfigureAwait(false);
        inventory = await SupportCreatureMarkerProjection.CompleteAsync(inventory, preparationRules, preparedAt, ct)
            .ConfigureAwait(false);
        entry = CharacterStateProjection.CompleteAppearanceProjection(appearance, support, entry, inventory);

        var equipment = inventory.Containers
            .Where(container => container.ContainerType == InventoryContainerType.Equipment)
            .SelectMany(container => container.Items)
            .Where(item => item.SlotIndex is >= 0 and <= 28 or 31)
            .ToDictionary(item => item.SlotIndex);
        for (var slot = 0; slot < defaultAvatars.Count; slot++)
        {
            var templateId = defaultAvatars[slot];
            if (templateId > 0 && !equipment.ContainsKey(slot))
                equipment.Add(slot, new(null, slot, StackableItemCore.Create(8, templateId, 0), ArrivingAvatar.Facts()));
        }

        // The support appearance never becomes a held item in the candidate's inventory.
        return new(support, entry, inventory with
        {
            Containers = [new(InventoryContainerType.Equipment, 0, equipment.Values.OrderBy(item => item.SlotIndex).ToArray())],
        }, active);
    }
}
