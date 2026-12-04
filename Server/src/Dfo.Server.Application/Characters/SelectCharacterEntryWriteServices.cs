using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Characters;

internal sealed class SelectCharacterSpawnService(ISelectedSessionPositionPersistence positions,
    Dfo.Server.Application.World.MoroLaboratoryTestEntrance? laboratory = null)
    : ISelectCharacterSpawnDomainService
{
    public async ValueTask<SelectCharacterResult> PlaceAtSpawnAsync(
        SelectedSessionIdentity session,
        SelectCharacterResult prepared,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(prepared);
        var spawn = laboratory is null ? prepared.World.Channel.Spawn
            : await laboratory.ResolveAsync(session, prepared, cancellationToken).ConfigureAwait(false);
        var resolved = new CharacterPositionState(
            spawn.TownId, spawn.AreaId, spawn.X, spawn.Y, spawn.Direction);
        var placed = prepared with
        {
            World = prepared.World with { Channel = prepared.World.Channel with { Spawn = spawn } },
            Character = prepared.Character with
            {
                Position = resolved,
                LastInnTownId = prepared.World.Channel.PersistsPosition
                    ? spawn.TownId : prepared.Character.LastInnTownId,
            },
        };
        if (placed.World.Channel.PersistsPosition)
        {
            await positions.PersistAsync(
                session.AccountId, session.CharacterId, resolved, cancellationToken)
                .ConfigureAwait(false);
        }

        return placed;
    }
}

internal sealed class DungeonEffectEntryRecoveryDomainService(
    IDungeonPersistentEffectRecoveryRepository dungeonEffects,
    ICharacterRosterDomainService rosters) : IDungeonEffectEntryRecoveryDomainService
{
    public async ValueTask<ActiveCharacterState?> RecoverAsync(
        AccountId accountId, ActiveCharacterState character, CancellationToken cancellationToken)
    {
        var recovery = await dungeonEffects.RecoverAsync(
            accountId, character.Identity.CharacterId, cancellationToken).ConfigureAwait(false);
        if (recovery.FailedCount > 0 || recovery.RemainingCount > 0)
            throw new InvalidDataException("Dungeon persistent effects were not completely recovered.");
        return recovery.RequiresReload
            ? await rosters.LoadForSelectionAsync(
                accountId, character.Identity.SlotIndex, cancellationToken).ConfigureAwait(false)
            : null;
    }
}

internal sealed class ExpertSkillEntryReconciliationDomainService(
    ICharacterEntryStateDomainService characterEntries,
    ICharacterEntryPreparationRuleService preparationRules,
    IExpertSkillContractReconciliationRepository expertSkillReconciliation) : IExpertSkillEntryReconciliationDomainService
{
    public async ValueTask<bool> ReconcileAsync(
        AccountId accountId, ActiveCharacterState character, CancellationToken cancellationToken)
    {
        var characterEntry = await characterEntries.LoadAsync(
            accountId,
            character.Identity.CharacterId,
            cancellationToken).ConfigureAwait(false);
        var learnedSkillIds = characterEntry.Skills.Pages.SelectMany(value => value.Skills)
            .Select(value => checked((int)value.SkillId)).Distinct().ToArray();
        var reconciliationDefinitions = await preparationRules.SkillPointsAsync(
            character.Identity.Job, character.Identity.GrowType, character.Progression.Level,
            learnedSkillIds, cancellationToken).ConfigureAwait(false);
        var freeBaseline = reconciliationDefinitions.FreeGrants.GroupBy(value => value.SkillId)
            .ToDictionary(group => group.Key, group => group.Max(value => value.Level));
        return await expertSkillReconciliation.ReconcileAsync(
            accountId, character.Identity.CharacterId,
            preparationRules.OverSkillPremiumTypes(), reconciliationDefinitions.Skills,
            freeBaseline, cancellationToken).ConfigureAwait(false);
    }
}

/// <remarks>
/// The group is the channel's own. The placement policy the snapshot reads its group from carries exactly that value
/// (<c>EntryPlacementRuleService</c>), so the group seeded here is the group the snapshot reads, without resolving the
/// placement a second time.
/// </remarks>
internal sealed class CharacterSkillGroupEntryDomainService(
    IEnumerable<ICharacterSkillGroupInitializer> skillGroupInitializers) : ICharacterSkillGroupEntryDomainService
{
    public async ValueTask InitializeAsync(
        AccountId accountId, ActiveCharacterState character, ChannelEntryIdentity channel,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(channel);
        var group = channel.CharacterSkillGroup;
        if (group == SkillGroup.Pve) return;
        var initializer = skillGroupInitializers.SingleOrDefault(value => value.Group == group)
            ?? throw new InvalidOperationException($"Skill group {group} has no entry initializer.");
        await initializer.InitializeAsync(accountId, character, cancellationToken).ConfigureAwait(false);
    }
}
