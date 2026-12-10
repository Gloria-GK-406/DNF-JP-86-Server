using System.Collections.Immutable;
using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Application.Benefits;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.World;

/// <summary>Materializes one complete cell before a dungeon run publishes it.</summary>
internal sealed class DungeonCellFactory(
    IDungeonRoomRuleService rooms,
    IItemPlacementRuleService placementRules,
    IMonsterDropDomainService loot,
    IExperienceRuleService experienceRules,
    IQuestEnemyDropDomainService questLoot,
    IQuestHelperGroundBonusDomainService questBonus,
    IHellRewardDomainService hellRewards, ILostLandDropRuleService lostLandDrops,
    IDropDrawMultiplierDomainService drawMultipliers, IDropMaterializationRuleService materialization, ILogger<DungeonCellFactory> logger,
    GameplayBenefitsQuery<DungeonCellCreationContext> dropBenefits, IGiantDragonRuleService giantDragons,
    IAncientGateRuleService ancientGateRules, DungeonPlacementDomainService placements) : IDungeonCellFactory
{
    public async ValueTask<DungeonCellSeed> CreateAsync(
        DungeonCellCreationContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Layout.Mode is DungeonRunMode.Altar)
            return DungeonCellSeed.CompleteEmpty(context.Cell, context.MapId) with { MechanismBlocksClear = true };
        context = context with
        {
            DrawMultipliers = await drawMultipliers.CurrentAsync(cancellationToken).ConfigureAwait(false),
        };
        var leader = context.Participants.Single(participant => participant.IsLeader);
        var participants = context.Participants
            .Select(participant => new MonsterDropParticipant(participant.AccountId, participant.CharacterId))
            .ToImmutableArray();
        var roomBenefits = await dropBenefits.ReadAsync(context, cancellationToken, GameplayBenefitScope.Global,
            DropBenefitScopes.Run(context.RunId)).ConfigureAwait(false);
        var sharedEquipmentBonuses = roomBenefits.Effects<SharedEquipmentDropBenefit>().ToImmutableArray();
        var contents = await rooms.DescribeAsync(context, cancellationToken)
            .ConfigureAwait(false);
        if (context.Layout.Mode is DungeonRunMode.Guardian { Plan: var guardian })
            // Native ProcStage starts at zero and shares this counter with later 035D summons.
            // A21 reads 035D identifiers as signed words; ordinary room random bases are unsuitable.
            return new(context.Cell, context.MapId, 0,
                contents.Actors.Where(actor => guardian.Towers.ContainsKey(actor.Actor.Code)).Select((actor, index) => new DungeonCellActorState(
                    checked((ushort)index), actor.Actor with
                    { Code = guardian.Towers[actor.Actor.Code].ResourceId, Level = checked((byte)guardian.Towers[actor.Actor.Code].Level), IsHostile = false }, actor.IsAiCharacter,
                    false, [], IsMonster: false)).ToArray(), []) { MechanismBlocksClear = true };

        var extras = await placements.ForCellAsync(context, cancellationToken).ConfigureAwait(false);
        var declaredActors = contents.Actors;
        var captureHere = context.Layout.CaptureAntonie?.Cell == context.Cell;
        if (extras.Count != 0)
        {
            var actorSlots = Math.Max(0, byte.MaxValue - declaredActors.Count - (captureHere ? 1 : 0));
            var monsters = extras.OfType<DungeonPlacement.Monster>()
                .Where(item => item.Actor is { Code: > 0, ActorType: < 3, Declaration: null, IsHostile: true })
                .Take(actorSlots).Select(item => item.Actor).ToArray();
            if (monsters.Length != 0)
                declaredActors = [.. declaredActors, .. rooms.Describe(monsters)];
        }

        var initial = materialization.Rule.SelectInitial(contents.GroundDrops);
        if (initial.Count.Discarded > 0)
            logger.LogWarning("Object drops of map {MapId} truncated: generated={Generated} kept={Kept}",
                context.MapId, initial.Count.Generated, initial.Count.Kept);
        var groundItems = new List<DungeonGroundItem>(initial.Count.Kept);
        foreach (var ground in initial.Items)
        {
            groundItems.Add(new DungeonGroundItem(
                ground.Number,
                ground.Drop.ItemId,
                Math.Max(1, ground.Drop.Count),
                ground.Drop.Durability,
                await placementRules.IsEquipmentAsync(ground.Drop.ItemId, cancellationToken)
                    .ConfigureAwait(false),
                DungeonGroundItemSource.Declared(ground.Drop.ObjectIndex)));
        }

        var actors = new List<DungeonCellActorState>(declaredActors.Count);
        for (var index = 0; index < declaredActors.Count; index++)
        {
            var described = declaredActors[index];
            var sequence = checked((ushort)(contents.FirstActorSequence + index));
            // Hell actors do not participate in ordinary boss XP/automatic room suppression.
            var isDummy = described.Actor.Declaration?.IsDummy == true && !described.RequiredCombatant;
            var isMonster = !isDummy && !described.IsHellTemplate
                && experienceRules.IsMonster(described.Actor.ActorType);
            IReadOnlyList<RolledDrop> pending = [];
            LostLandKillBonus? lostLandBonus = null;
            var eligibleForGroupReward = false;
            if (context.Layout.Mode is not DungeonRunMode.AntonRaid && !isDummy
                && (described.IsHellTemplate || isMonster || described.IsAiCharacter))
            {
                var dropContext = new MonsterDropContext(
                    context.RunId,
                    context.Layout.DungeonId,
                    context.Layout.Seed,
                    context.Cell,
                    context.MapId,
                    context.Difficulty,
                    sequence,
                    context.Layout.LevelOf(described.Actor.Level),
                    described.Actor.ActorType,
                    leader.CharacterId,
                    participants, context.DrawMultipliers)
                {
                    RandomDropCount = described.Actor.RandomDropCount,
                    AllowsActivityMonsterDrops = isMonster && !context.Layout.IsPractice
                        && context.Layout.Mode.Kind == DungeonRunKind.Ordinary,
                    GiantDragonOrbBonusPercent = context.Layout.Mode is DungeonRunMode.GiantDragon
                        && described.Actor.IsBoss && context.Layout.KindOf(context.Cell) == DungeonRoomKind.Boss
                            ? giantDragons.ResolveOrbDropBonus(context.Layout.DungeonId, described.Actor.Code,
                                context.Layout.GiantDragonCardsAtEntry.Values) : 0,
                    EpicRoadEquipmentDrops = (context.Layout.Mode as DungeonRunMode.EpicRoad)?.DropsEquipment,
                    DeferIndependentDropsToDeath = ancientGateRules.IsGuardian(context.Layout, context.MapId, described.Actor.Code),
                    SharedEquipmentBonuses = sharedEquipmentBonuses,
                    DimensionOrdinaryEntrants = (context.Layout.Mode as DungeonRunMode.Dimension)?.OrdinaryEntrants,
                    SourceType = described.IsAiCharacter
                        ? IndependentDropSourceType.APC : IndependentDropSourceType.Monster,
                };
                if (described.IsHellTemplate)
                {
                    if (described.HellGroupIndex is not > 0) throw new InvalidDataException("Hell actor is missing its group identity.");
                    var frozen = await hellRewards.FreezeActorAsync(described.Actor.Code, dropContext, cancellationToken).ConfigureAwait(false);
                    pending = frozen.Loot;
                    eligibleForGroupReward = frozen.EligibleForGroupReward;
                }
                else
                {
                    var generated = new List<RolledDrop>(await loot.GenerateGroundAsync(
                        described.Actor.Code, dropContext, cancellationToken).ConfigureAwait(false));
                    foreach (var participant in participants)
                        generated.AddRange(await loot.GeneratePersonalAsync(
                            described.Actor.Code, participant.CharacterId, dropContext, cancellationToken)
                            .ConfigureAwait(false));
                    var lostLand = await lostLandDrops.PrepareAsync(context, described, sequence, cancellationToken)
                        .ConfigureAwait(false);
                    generated.AddRange(lostLand.Regular);
                    // The round table awards its seal to each member at boss-room settlement.
                    if (context.Layout.Mode is DungeonRunMode.RoundTable)
                        generated.RemoveAll(drop => drop.ItemId == RoundTableDungeonRuleService.SealItemId);
                    lostLandBonus = lostLand.Bonus;
                    pending = generated;
                }
                var landing = pending.Count(drop => drop.Delivery == RolledDropDelivery.Ground);
                var capacity = materialization.Rule.InspectFrozenDeath(landing);
                if (capacity.Discarded > 0)
                    logger.LogWarning("Drops of actor {Sequence} code {Code} exceed materialization capacity and will be truncated at death: generated={Generated} kept={Kept}",
                        sequence, described.Actor.Code, capacity.Generated, capacity.Kept);
            }

            actors.Add(new DungeonCellActorState(
                sequence,
                described.Actor,
                described.IsAiCharacter,
                IsDead: false,
                pending.ToArray(),
                isMonster) { IsNamedMonster = isMonster && described.IsNamedMonster, LostLandBonus = lostLandBonus, RequiredCombatant = described.RequiredCombatant,
                    IsHellTemplate = described.IsHellTemplate, HellOrder = described.HellOrder,
                    HellGroupIndex = described.HellGroupIndex, EligibleForHellGroupReward = eligibleForGroupReward,
                    ObjectTemplateOwner = described.ObjectTemplateOwner, ObjectTemplateIndex = described.ObjectTemplateIndex });
        }

        if (context.Layout.CaptureAntonie is { } capture && context.Cell == capture.Cell
            && actors.Count < byte.MaxValue)
        {
            // Keep the ordinary map indices in place and give the event actor its own death identity.
            var sequence = checked((ushort)(contents.FirstActorSequence + actors.Count));
            actors.Add(new(sequence, new DungeonRoomActor(capture.MonsterCode, context.Layout.BasisLevel,
                ActorType: 0, RandomDropCount: 0), false, false, []) { IsCaptureAntonieTarget = true });
        }

        var hellGroups = new List<DungeonCellHellGroupState>();
        foreach (var group in actors.Where(x => x.IsHellTemplate).GroupBy(x => x.HellGroupIndex!.Value))
        {
            var hell = (context.Layout.Mode as DungeonRunMode.Hell)?.Plan ?? throw new InvalidDataException("Hell actors require a frozen entry plan.");
            var drop = new MonsterDropContext(context.RunId, context.Layout.DungeonId, context.Layout.Seed,
                context.Cell, context.MapId, context.Difficulty, group.First().Sequence,
                context.Layout.BasisLevel, 0, leader.CharacterId, participants, context.DrawMultipliers);
            var pending = group.Any(x => x.EligibleForHellGroupReward)
                ? await hellRewards.FreezeGroupAsync(new(drop, hell.Difficulty, group.Key, context.Layout.BasisLevel), cancellationToken).ConfigureAwait(false)
                : [];
            hellGroups.Add(new(group.Key, group.Select(x => x.Sequence).ToArray(), pending.ToArray()));
        }

        var objects = new List<DungeonCellObjectState>(contents.Objects.Count);
        foreach (var declared in contents.Objects)
        {
            var request = new QuestEnemyDropRequest(QuestEnemyType.PassiveObject, declared.Code,
                declared.Id.RandomIdentity, context.Layout.DungeonId, context.Difficulty,
                context.Layout.Seed, context.Cell.X, context.Cell.Y, context.MapId);
            var pending = new List<RolledDrop>();
            if (context.Layout.Mode is not DungeonRunMode.AntonRaid)
                foreach (var participant in participants)
                    pending.AddRange(await questLoot.DrawAsync(request, participant, cancellationToken).ConfigureAwait(false));
            objects.Add(new(declared, pending.ToArray()));
        }

        if (extras.Count != 0)
        {
            var nativeSpawns = context.Layout.RandomObjects.Where(spawn => spawn.Cell == context.Cell).ToArray();
            // DIE_MONSTER names a passive object by template code, so a placement must be unambiguous.
            var objectCodes = contents.Objects.Select(obj => obj.Code)
                .Concat(nativeSpawns.Select(spawn => spawn.ObjectId)).ToHashSet();
            var slots = byte.MaxValue - nativeSpawns.Length;
            var index = 0;
            foreach (var item in extras.OfType<DungeonPlacement.Breakable>())
            {
                if (index >= slots) break;
                var spawn = item.Spawn;
                if (spawn.ObjectId <= 0 || !objectCodes.Add(spawn.ObjectId)) continue;
                var identity = new DungeonObjectId(DungeonObjectSection.RuntimePlacement, index++);
                var declared = new DungeonRoomObject(identity, spawn.ObjectId, spawn.X, spawn.Y, Z: 0);
                objects.Add(new(declared, []) { Placement = spawn });
            }
        }

        var seed = new DungeonCellSeed(
            context.Cell,
            context.MapId,
            contents.FirstActorSequence,
            actors,
            groundItems)
        {
            Objects = objects.ToArray(), HellGroups = hellGroups.ToArray(), Mechanisms = contents.Mechanisms,
            DrawMultipliers = context.DrawMultipliers,
        };
        return await questBonus.ApplyAsync(context, seed, cancellationToken).ConfigureAwait(false);
    }
}
