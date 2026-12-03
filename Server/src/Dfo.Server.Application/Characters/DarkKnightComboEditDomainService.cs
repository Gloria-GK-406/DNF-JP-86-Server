using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Characters;

internal sealed class DarkKnightComboEditDomainService(
    ISelectedCharacterCurrentViewDomainService views,
    IOnlineCharacterRuntimeDomainService onlineCharacters,
    ICharacterSkillStateDomainService skillState,
    ICharacterSkillDomainStoreService skillStore,
    ICharacterSkillRuleService rules,
    IDomainTransactionAccessor transactions) : ICharacterDarkKnightComboEditDomainService
{
    public async ValueTask<IReadOnlyList<DarkKnightComboSequence>?> MergeAsync(
        SelectedSessionIdentity session, byte pageIndex, IReadOnlyList<DarkKnightComboSequence> saved,
        IReadOnlyList<DarkKnightComboSequence> changes, CancellationToken ct)
    {
        var skills = await GetEditableSkillsAsync(session, pageIndex, ct).ConfigureAwait(false);
        var page = skills?.Pages.SingleOrDefault(value => value.PageIndex == pageIndex);
        return page is not null && rules.AreDarkKnightComboChangesValid(changes, page.Skills)
            ? Merge(saved, changes)
            : null;
    }

    private static IReadOnlyList<DarkKnightComboSequence> Merge(
        IReadOnlyList<DarkKnightComboSequence> saved, IReadOnlyList<DarkKnightComboSequence> changes)
    {
        var editedRoots = changes.Select(change => change.RootSkillId).ToHashSet();
        var assignedChildren = changes.SelectMany(change => change.ChildSkillIds).ToHashSet();

        // Moving a child to an edited column takes it out of the old column.
        return saved.Where(sequence => !editedRoots.Contains(sequence.RootSkillId))
            .Select(sequence => sequence with
            {
                ChildSkillIds = sequence.ChildSkillIds.Where(child => !assignedChildren.Contains(child)).ToArray(),
            })
            .Concat(changes)
            .OrderBy(sequence => sequence.RootSkillId)
            .ToArray();
    }

    public async ValueTask<DarkKnightComboExtensionReset> ResetExtensionAsync(
        SelectedSessionIdentity session, byte pageIndex, CancellationToken ct)
    {
        var skills = await GetEditableSkillsAsync(session, pageIndex, ct).ConfigureAwait(false);
        var page = skills?.Pages.SingleOrDefault(value => value.PageIndex == pageIndex);
        if (skills is null || page is null)
            return new(false);

        var moves = rules.PlanDarkKnightExtensionReset(page.Skills);
        if (moves is null)
            return new(false);
        if (moves.Count == 0)
            return new(true);
        if (page.Skills.Any(skill => skill.Slot < 0))
            throw new InvalidOperationException("A Dark Knight extension reset encountered a temporary skill slot.");

        var build = skillStore.Get(session.CharacterId, SkillGroup.Pve, new SkillBuildId(pageIndex));
        foreach (var (from, to) in moves)
            await build.SwapSlotsAsync(from, to, ct).ConfigureAwait(false);

        var updatedPage = page with
        {
            Skills = page.Skills.Select(skill => moves.TryGetValue(skill.Slot, out var slot)
                    ? skill with { Slot = slot }
                    : skill)
                .OrderBy(skill => skill.Slot).ToArray(),
        };
        return new(true, skills with
        {
            Pages = skills.Pages.Select(value => value.PageIndex == pageIndex ? updatedPage : value).ToArray(),
        });
    }

    private async ValueTask<CharacterSkillsEntryState?> GetEditableSkillsAsync(
        SelectedSessionIdentity session, byte pageIndex, CancellationToken ct)
    {
        if (transactions.Current is null)
            throw new InvalidOperationException("Dark Knight combo edits require a domain transaction.");

        if (pageIndex > 1 || onlineCharacters.StandingOf(session) is null
            || await views.TryLoadAsync(session, ct).ConfigureAwait(false) is not { } view
            || !rules.CanEditDarkKnightCombos(view.Character.Identity.Job)
            || view.World.Channel.SkillGroup != SkillGroup.Pve)
            return null;

        var build = new SkillBuildId(pageIndex);
        var builds = await skillState.BuildsAsync(session.CharacterId, ct).ConfigureAwait(false);
        return builds.Active == build && builds.IsUnlocked(build) ? view.CharacterEntry.Skills : null;
    }
}
