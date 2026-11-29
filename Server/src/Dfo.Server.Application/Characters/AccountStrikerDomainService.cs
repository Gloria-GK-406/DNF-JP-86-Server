using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Characters;

internal sealed class AccountStrikerDomainService(
    ICharacterRosterDomainService rosters,
    ICharacterSkillStateDomainService skills,
    IAccountStrikerDefinitionSource definitions,
    ICharacterMercenarySupportTable relations,
    ICharacterEntryStateDomainService entries,
    ICharacterInventoryEntryDomainService inventories,
    ICharacterEntryPreparationRuleService preparationRules,
    ICharacterAppearanceRuleService appearance)
    : IAccountStrikerSkillQueryDomainService, IAccountStrikerSelectionDomainService
{
    public async ValueTask<AccountStrikerSkillPage?> ReadAsync(
        AccountId account, CharacterId requester, ushort rosterPosition, CancellationToken ct)
    {
        var roster = await rosters.GetAccountRosterAsync(account, ct).ConfigureAwait(false);
        // The filtered UI still sends a position in the full account roster.
        if (rosterPosition >= roster.Characters.Count || roster.Characters[rosterPosition].CharacterId == requester)
            return null;

        var candidate = roster.Characters[rosterPosition];
        var active = await ReadActivePageAsync(candidate.CharacterId, ct).ConfigureAwait(false);
        return active is null ? null : new(CharacterCareer.FromPacked(candidate.Job, candidate.GrowType), active.Skills);
    }

    public async ValueTask<AccountStrikerSelectionResult> ChooseAsync(
        AccountId account, CharacterId owner, byte rosterPosition, ushort skillId, DateTimeOffset preparedAt,
        CancellationToken ct)
    {
        var roster = await rosters.GetAccountRosterAsync(account, ct).ConfigureAwait(false);
        if (rosterPosition >= roster.Characters.Count || !roster.Characters.Any(member => member.CharacterId == owner))
            return AccountStrikerSelectionResult.Refused;

        var candidate = roster.Characters[rosterPosition];
        if (candidate.CharacterId == owner && skillId == 0)
        {
            await relations.ClearAsync(owner, ct).ConfigureAwait(false);
            return AccountStrikerSelectionResult.Cleared;
        }
        if (candidate.CharacterId == owner || skillId == 0)
            return AccountStrikerSelectionResult.Refused;

        var projection = await ProjectAsync(account, owner, candidate, skillId, preparedAt, ct).ConfigureAwait(false);
        if (projection is null)
            return AccountStrikerSelectionResult.Refused;

        await relations.SaveAsync(new(owner.Value, 0, candidate.CharacterId.Value, skillId, projection.StrikerSkillId), ct)
            .ConfigureAwait(false);
        return new(true, projection);
    }

    public async ValueTask<AccountEntryState> CompleteEntryAsync(
        AccountCharacterRoster roster, CharacterId owner, AccountEntryState account, DateTimeOffset preparedAt,
        CancellationToken ct)
    {
        var saved = account.Relations.CharacterRelations.SingleOrDefault(row => row.OwnerCharacterId == owner && row.Slot == 0);
        if (saved is null)
            return account;

        var candidate = roster.Characters.SingleOrDefault(member => member.CharacterId == saved.SupportCharacterId);
        var projected = candidate is null || candidate.CharacterId == owner
            ? null
            : await ProjectAsync(account.AccountId, owner, candidate, saved.SkillId, preparedAt, ct).ConfigureAwait(false);

        var completed = account.Relations.CharacterRelations.Where(row => row.OwnerCharacterId != owner).ToList();
        if (projected is not null)
            completed.Add(projected);
        return account with { Relations = account.Relations with { CharacterRelations = completed } };
    }

    private async ValueTask<AccountCharacterRelationEntryState?> ProjectAsync(
        AccountId account, CharacterId owner, CharacterSummary candidate, int skillId,
        DateTimeOffset preparedAt, CancellationToken ct)
    {
        var career = CharacterCareer.FromPacked(candidate.Job, candidate.GrowType);
        var key = ((int)career.Job, (int)career.GrowType);
        var definition = definitions.Load();
        if (definition.MaximumSelections != 1 || candidate.Level < definition.MinimumLevel
            || (career.Awakening == 0 && career.Job is not (9 or 10))
            || !definition.SkillScripts.TryGetValue((key.Item1, key.Item2, skillId), out var strikerScript))
            return null;

        var active = await ReadActivePageAsync(candidate.CharacterId, ct).ConfigureAwait(false);
        if (active is null || !active.Skills.Any(skill => skill.SkillId == skillId && skill.Level > 0)
            || active.Skills.Count > byte.MaxValue
            || active.Skills.Any(skill => skill.Slot is < 0 or > byte.MaxValue || skill.SkillId is 0 or > ushort.MaxValue))
            return null;

        var support = await rosters.LoadForSelectionAsync(account, candidate.SlotIndex, ct).ConfigureAwait(false);
        var entry = await entries.LoadAsync(account, candidate.CharacterId, ct).ConfigureAwait(false);
        var inventory = await inventories.ReadCurrentAsync(account, candidate.CharacterId, ct).ConfigureAwait(false);
        inventory = await SupportCreatureMarkerProjection.CompleteAsync(inventory, preparationRules, preparedAt, ct)
            .ConfigureAwait(false);
        entry = CharacterStateProjection.CompleteAppearanceProjection(appearance, support, entry, inventory);
        return new(owner, 0, candidate.CharacterId, skillId, strikerScript,
            new AccountSupportCharacterEntryState(support, entry, inventory, active,
                definition.DefaultAvatars.GetValueOrDefault(key) ?? []));
    }

    private async ValueTask<CharacterSkillPageState?> ReadActivePageAsync(CharacterId character, CancellationToken ct)
    {
        var facts = await skills.ReadAsync(character, ct).ConfigureAwait(false);
        if (facts is null)
            return null;

        var builds = await skills.BuildsAsync(character, ct).ConfigureAwait(false);
        return facts.Pages.SingleOrDefault(page => page.PageIndex == builds.Active.Value);
    }
}
