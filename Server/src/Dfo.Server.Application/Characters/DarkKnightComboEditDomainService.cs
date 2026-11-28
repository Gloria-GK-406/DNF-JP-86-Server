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
    private const byte DarkKnightJob = 9;
    // A21 builds the root ID as 118 + grid index. DSSwordmanSkill.lst names these six roots.
    private const int FirstComboRoot = 118;
    private const int ComboRootCount = 6;

    public async ValueTask<IReadOnlyList<DarkKnightComboSequence>?> MergeAsync(
        SelectedSessionIdentity session, byte pageIndex, IReadOnlyList<DarkKnightComboSequence> saved,
        IReadOnlyList<DarkKnightComboSequence> changes, CancellationToken ct)
    {
        var skills = await GetEditableSkillsAsync(session, pageIndex, ct).ConfigureAwait(false);
        var page = skills?.Pages.SingleOrDefault(value => value.PageIndex == pageIndex);
        return page is null ? null : Merge(saved, changes, page.Skills);
    }

    private static IReadOnlyList<DarkKnightComboSequence>? Merge(
        IReadOnlyList<DarkKnightComboSequence> saved, IReadOnlyList<DarkKnightComboSequence> changes,
        IReadOnlyList<CharacterSkillState> learned)
    {
        var learnedIds = learned.Where(skill => skill.Level > 0).Select(skill => skill.SkillId).ToHashSet();
        var editedRoots = new HashSet<ushort>();
        var assignedChildren = new HashSet<ushort>();
        foreach (var change in changes)
        {
            if (!IsComboRoot(change.RootSkillId) || !editedRoots.Add(change.RootSkillId))
                return null;

            foreach (var child in change.ChildSkillIds)
            {
                if (child is 0 or > (ushort)short.MaxValue || IsComboRoot(child)
                    || !learnedIds.Contains(child) || !assignedChildren.Add(child))
                    return null;
            }
        }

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

    private static bool IsComboRoot(ushort skillId) => skillId is >= FirstComboRoot and < FirstComboRoot + ComboRootCount;

    public async ValueTask<DarkKnightComboExtensionReset> ResetExtensionAsync(
        SelectedSessionIdentity session, byte pageIndex, CancellationToken ct)
    {
        var skills = await GetEditableSkillsAsync(session, pageIndex, ct).ConfigureAwait(false);
        var page = skills?.Pages.SingleOrDefault(value => value.PageIndex == pageIndex);
        if (skills is null || page is null)
            return new(false);

        var moves = PlanExtensionMoves(page.Skills, rules);
        if (moves is null)
            return new(false);
        if (moves.Count == 0)
            return new(true);

        var build = skillStore.Get(session.CharacterId, SkillGroup.Pve, new SkillBuildId(pageIndex));
        foreach (var (from, to) in moves)
        {
            if (!await build.SwapSlotsAsync(from, to, ct).ConfigureAwait(false))
                throw new InvalidOperationException("A Dark Knight extension slot changed during its transaction.");
        }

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

    private static IReadOnlyDictionary<short, short>? PlanExtensionMoves(
        IReadOnlyList<CharacterSkillState> page, ICharacterSkillRuleService rules)
    {
        var occupied = page.Select(skill => (int)skill.Slot).ToHashSet();
        // The native skill manager rejects these occupied/unswappable destinations.
        occupied.UnionWith(Enumerable.Range(138, 12));
        var moves = new Dictionary<short, short>();
        foreach (var skill in page.Where(skill => skill.Slot is >= SkillHotkeySlots.SecondRowStart
                     and < SkillHotkeySlots.SecondRowEnd).OrderBy(skill => skill.Slot))
        {
            var destination = rules.Get(DarkKnightJob, checked((int)skill.SkillId))?.FindAvailableSlot(occupied);
            if (destination is null)
                return null;

            occupied.Add(destination.Value);
            moves.Add(skill.Slot, destination.Value);
        }
        return moves;
    }

    private async ValueTask<CharacterSkillsEntryState?> GetEditableSkillsAsync(
        SelectedSessionIdentity session, byte pageIndex, CancellationToken ct)
    {
        if (transactions.Current is null)
            throw new InvalidOperationException("Dark Knight combo edits require a domain transaction.");

        if (pageIndex > 1 || onlineCharacters.StandingOf(session) is null
            || await views.TryLoadAsync(session, ct).ConfigureAwait(false) is not { } view
            || view.Character.Identity.Job != DarkKnightJob || view.World.Channel.SkillGroup != SkillGroup.Pve)
            return null;

        var build = new SkillBuildId(pageIndex);
        var builds = await skillState.BuildsAsync(session.CharacterId, ct).ConfigureAwait(false);
        return builds.Active == build && builds.IsUnlocked(build) ? view.CharacterEntry.Skills : null;
    }
}
