using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Characters;

/// <summary>
/// A character addressed by its persistent identity, with facts read on demand.
/// </summary>
/// <remarks>
/// It holds an identity and the things it needs to look facts up, and nothing else. Every question
/// reads what is there when it is asked, so there is no copy of the character here to fall out of
/// step with a use case that was taken back.
///
/// It answers only for the character's own body and so sits below the world: where the character
/// stands, whether it may use an item, and experience priced from an occasion and settled as an
/// effect are asked of the services above it, which reach the character through
/// <see cref="ICharacterDomainService"/>. Anything here that reached a dungeon, a tower or the
/// effects would close a loop through every one of them.
/// </remarks>
internal sealed partial class PlayingCharacter(
    CharacterId characterId,
    ICharacterCarriedGoldTable carriedGold,
    ICarriedGoldRuleService goldRules,
    ICharacterTable characters,
    ICharacterSkillPointDomainService skillPoints,
    ICharacterStatRuleService statRules,
    ICharacterSkillStateDomainService skillState,
    IExperienceRuleService experienceRules,
    IExperienceCapsuleDomainService capsules,
    IAccountHonorDomainService honor,
    Dfo.Server.Abstractions.Transactions.IDomainTransactionAccessor transactions,
    Dfo.Server.Abstractions.DomainEvents.IEventService events) : ICharacter
{
    public CharacterId Id => characterId;

    public async ValueTask<CharacterBaseStats?> BaseStatsAsync(CancellationToken cancellationToken)
    {
        if (await characters.FindStandingAsync(characterId, cancellationToken).ConfigureAwait(false) is not { } standing)
            return null;
        await statRules.InitializeAsync(cancellationToken).ConfigureAwait(false);
        return statRules.GetStats(CharacterCareer.FromPacked(checked((byte)standing.Job), checked((byte)standing.GrowType)), (await ProgressAsync(cancellationToken).ConfigureAwait(false))!.Level);
    }

    public async ValueTask<IReadOnlyList<CharacterLearnedSkillPage>?> LearnedSkillsAsync(CancellationToken cancellationToken) =>
        (await skillState.ReadAsync(characterId, cancellationToken).ConfigureAwait(false))?.LearnedPages;

    public ValueTask<CharacterSkillPointLedger?> SkillPointLedgerAsync(CancellationToken cancellationToken) =>
        skillPoints.LedgerAsync(characterId, cancellationToken);


    /// <remarks>
    /// The row, for the reason the progress below is read from the row: a session carries a copy of
    /// what the character is, and a copy is what somebody has to remember to correct. Nothing
    /// corrects this one -- a character's job changes when it awakens -- and until now the only way
    /// to ask what a character was, holding nothing but its identifier, was to find its session
    /// first and read that copy.
    /// <para>
    /// Two of these four are also on the standing read, which prices what a character is entitled
    /// to. They are not read through it: that read needs the level beside the job and this question
    /// must not depend on how far along the character is. The overlap is two columns of one row,
    /// not two sources.
    /// </para>
    /// </remarks>
    public async ValueTask<CharacterIdentityState?> IdentityAsync(
        CancellationToken cancellationToken) =>
        await characters.FindIdentityAsync(characterId, cancellationToken).ConfigureAwait(false)
            is { } identity
            ? new CharacterIdentityState(
                characterId,
                checked((ushort)identity.SlotIndex),
                identity.Name,
                checked((byte)identity.Job),
                checked((byte)identity.GrowType))
            : null;

    /// <remarks>
    /// Experience is read for every question and clamped to the playable range. Level is derived
    /// from that experience and the archive's cumulative thresholds; the stored level column is
    /// only a compatibility projection for SQL readers, never another source of progression.
    /// </remarks>
    public async ValueTask<CharacterProgressionState?> ProgressAsync(
        CancellationToken cancellationToken) =>
        await characters.FindProgressAsync(characterId, cancellationToken).ConfigureAwait(false)
            is { } progress
            ? experienceRules.CharacterScale().ProgressFor(progress.Experience)
            : null;

    /// <remarks>
    /// Handed straight on. Working the ledger out needs the archive as well as four tables, and
    /// what it comes to is the same answer whoever asks -- so it lives in one service that anything
    /// can reach, and a character is one of the things that reaches it rather than a second place
    /// that knows how.
    /// </remarks>
    public ValueTask<CharacterSkillProtocolMirrorState?> RemainingSkillPointsAsync(
        CancellationToken cancellationToken) =>
        skillPoints.RemainingAsync(characterId, cancellationToken);

    public async ValueTask<int> GoldAsync(CancellationToken cancellationToken) =>
        (await carriedGold.FindAsync(characterId, cancellationToken).ConfigureAwait(false))
            ?.Carried ?? 0;

    /// <remarks>
    /// The cap is worked out from what the same read answers with -- the level and the stored
    /// upgrade -- and handed to the store, which applies it inside the statement that adds. That
    /// is why the cap is not compared here: a comparison made in this method would be a read
    /// followed by a write, and two arrivals answered at once would each pass it.
    /// <para>
    /// A character this server does not have is given nothing rather than opened a row. Inventing
    /// one here would put a figure on a character nobody can play.
    /// </para>
    /// </remarks>
    public async ValueTask<int> AddGoldAsync(int amount, CancellationToken cancellationToken)
    {
        if (await carriedGold.FindAsync(characterId, cancellationToken).ConfigureAwait(false)
            is not { } standing)
        {
            return 0;
        }

        var ceiling = goldRules.CarryLimitFor(standing.Level, standing.StoredCarryLimit);
        return await carriedGold
            .AddAsync(characterId, amount, ceiling, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <remarks>
    /// No cap is read: taking gold away cannot carry anyone past one. The refusal is the store's
    /// answer rather than a comparison made here, for the reason the addition's cap is the store's
    /// -- two charges answered at once must not both pass a test only one of them could afford.
    /// </remarks>
    public ValueTask<int?> TrySpendGoldAsync(int amount, CancellationToken cancellationToken) =>
        carriedGold.TryTakeAsync(characterId, amount, cancellationToken);
}

/// <summary>
/// The archive's declaration, judged against what a character is and where it stands.
/// </summary>
/// <remarks>
/// Nothing here can find a character, and that is the point. Every fact it compares arrives as a
/// value, so the four comparisons and the order they are made in can be checked without a session,
/// a directory or a database -- and the same judgement serves whoever else comes to need it. The
/// archive it judges against is read here too, so that a judgement and the effects planned from it
/// are made against one declaration rather than two lookups that could disagree.
/// </remarks>
internal sealed class ItemUseRuleService(
    IItemUseRuleDefinitionSource rules) : IItemUseRuleService
{
    public async ValueTask<ItemUseRule?> RuleForAsync(int itemId, CancellationToken cancellationToken)
    {
        var rule = await rules.GetAsync(itemId, cancellationToken).ConfigureAwait(false);

        // The converters still require an explicitly declared playable job.
        if (rule is { Action: "[absolute bind cube]", Jobs.UnrecognizedTokens.Count: > 0 }
            && rule.Jobs.UnrecognizedTokens.All(token => token == "[creator mage]"))
        {
            var jobs = rule.Jobs.JobFamilies.Where(job => job != QuestJobRequirement.Unrecognized).ToArray();
            return rule with { Jobs = new ItemJobRestriction(IsExactAll: false, jobs) };
        }

        // These town actions declare an assault exclusion, which grants no place.
        if (rule is { Action: "[random recovery fatigue]" or "[class change]" or CharacterRenameDomainService.CardAction, Places.UnrecognizedTokens.Count: > 0 }
            && rule.Places.UnrecognizedTokens.All(token => token.Equals("[dont use assult]", StringComparison.OrdinalIgnoreCase)))
        {
            var places = rule.Places.Places.Where(place => place != ItemUsePlace.Unrecognized).ToArray();
            return rule with { Places = new ItemPlaceRestriction(IsUnrestricted: false, places) };
        }

        return rule;
    }

    public ItemCooldownPolicy? CooldownFor(int itemId, ItemUseRule rule, bool useSessionCooldown = false)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (!rule.IsReadable || rule.CooldownMilliseconds <= 0
            || rule.Action is "[add fatigue]" or "[random recovery fatigue]")
            return null;

        if (!rule.CooldownMaintenance.PersistOnServer && !useSessionCooldown) return null;
        var scope = rule.CooldownMaintenance.PersistOnServer
            ? ItemCooldownScope.Persistent : ItemCooldownScope.SelectedSession;
        // Group 99 is the existing experience-potion family. Other PVF groups continue to
        // drive client-side sharing; only an explicit server rule can give them a durable key.
        var shares = scope == ItemCooldownScope.SelectedSession
            ? rule.CooltimeGroup > 0
            : rule.CooltimeGroup == 99 && rule.ExpBonusRate > 0;
        var key = shares
            ? ItemCooldownKey.ForGroup(rule.CooltimeGroup)
            : ItemCooldownKey.ForItem(itemId);
        return new(key, scope, TimeSpan.FromMilliseconds(rule.CooldownMilliseconds));
    }

    public ItemUsability Judge(ItemUseRule rule, ItemUseCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(candidate);

        // The permanent reasons come first. A cooldown expires, so reporting it in front of a level
        // the character has not reached sends the player away to wait for something that will not
        // help -- and cooldowns are shared, so the item that started the wait need not be the item
        // being refused. The order is the answer as much as the comparisons are.
        if (candidate.Level < rule.MinimumLevel)
        {
            return ItemUsability.LevelTooLow;
        }

        if (!rule.Jobs.Allows(candidate.JobFamily))
        {
            return ItemUsability.JobMismatch;
        }

        if (!rule.Places.Allows(candidate.Place))
        {
            return ItemUsability.PlaceNotAllowed;
        }

        // A declaration with no cooldown of its own cannot be waiting, whatever the register says
        // about the key it would have shared. Asked here rather than beside the lookup, so that the
        // two never answer differently about one declaration.
        return rule.CooldownMilliseconds > 0 && candidate.IsCoolingDown
            ? ItemUsability.OnCooldown
            : ItemUsability.Allowed;
    }
}
