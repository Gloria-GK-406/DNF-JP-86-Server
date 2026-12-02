using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Data.Characters;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.Characters;

/// <summary>
/// What a character supplies to the item-use judgement: what it is, where it stands, and whether it is
/// waiting on a cooldown. What the judgement does with those is the archive's business and lives in a
/// service that could not find a character if it wanted to.
/// </summary>
/// <remarks>
/// Whether the character is in a dungeon is the participation registry's answer, which ordinary runs and
/// both towers claim.
/// </remarks>
internal sealed class CharacterItemUseDomainService(
    ICharacterDomainService characters,
    IItemUseRuleService judgement,
    ConsumableCooldownDomainService cooldowns, TimeProvider clock,
    ITownAreaDomainService townAreas,
    IDungeonParticipationDomainService participation,
    IEntryPlacementRuleService placement, ISelectedSessionDomainService sessions,
    CharacterActivityReading activityReading, DungeonParticipationActivityReader participationActivity) : ICharacterItemUseDomainService
{
    public ValueTask<ItemUsability> CanUseAsync(CharacterId character, int itemId, CancellationToken cancellationToken) =>
        CanUseAtAsync(character, itemId, clock.GetUtcNow(), cancellationToken);

    public async ValueTask<ItemUsability> CanUseAtAsync(
        CharacterId character, int itemId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var rule = await judgement.RuleForAsync(itemId, cancellationToken)
            .ConfigureAwait(false);

        // Unreadable restrictions cannot authorize an item use.
        if (rule is null || !rule.IsReadable)
        {
            return ItemUsability.NotAUsableItem;
        }

        var facts = await FactsAsync(character, judgement.CooldownFor(itemId, rule), at, cancellationToken)
            .ConfigureAwait(false);
        return facts is null ? ItemUsability.CharacterStateUnavailable : judgement.Judge(rule, facts);
    }

    public async ValueTask<ItemUseCandidate?> FactsAsync(
        CharacterId character, ItemCooldownPolicy? cooldown, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var entity = characters.Get(character);
        if (await PlaceAsync(character, cancellationToken).ConfigureAwait(false) is not { } place
            || await entity.IdentityAsync(cancellationToken).ConfigureAwait(false) is not { } identity
            || await entity.ProgressAsync(cancellationToken).ConfigureAwait(false) is not { } progress)
            return null;
        return new(progress.Level, CharacterJobFamilies.Resolve(identity.Job), place,
            await cooldowns.IsActiveAsync(character, cooldown, at, cancellationToken).ConfigureAwait(false));
    }

    public async ValueTask<ItemUsePlace?> PlaceAsync(CharacterId character, CancellationToken cancellationToken)
    {
        if (InDungeon(character))
            return ItemUsePlace.Dungeon;
        if (townAreas.Find(character) is not { } town)
            return null;
        return await placement.IsSeriaRoomAsync(town.Area, cancellationToken).ConfigureAwait(false)
            ? ItemUsePlace.SeriaRoom : ItemUsePlace.Village;
    }

    // Item use names its character alone. A character with a current selection is asked through the admission table;
    // one without has no session to ask about, so the participation is asked by character as before (spec-005
    // category d). Only the participation reader is taken: the duel seat and street assault owners the full set reads
    // reach back here (RQ-008).
    private bool InDungeon(CharacterId character) => sessions.FindByCharacter(character) is { } current
        ? activityReading.Conflict(ActivityAdmission.TownItemAction, current, participationActivity) is not null
        : participation.Find(character) is not null;
}
