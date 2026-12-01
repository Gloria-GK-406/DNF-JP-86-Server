using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Parties;

namespace Dfo.Server.Application.World;

internal sealed class AncientGateEntryDomainService(IPartyService parties, IPartyAncientGateInterestDomainService interest,
    IDungeonStructureRuleService structures, IDomainTransactionAccessor transactions)
{
    internal async ValueTask<(DungeonLayout Layout, PartyKey? EncounterParty)> TrySelectVariantAsync(DungeonLayout ordinary,
        DungeonEntryFacts facts, IReadOnlyList<DungeonRunParticipant> participants, CancellationToken ct)
    {
        if (facts.IsPractice || facts.Intent.Kind is not (DungeonEntryIntentKind.Interactive or DungeonEntryIntentKind.OrdinaryRechallenge)
            || !AncientGateRules.Eligible(ordinary, participants.Count)
            || AncientGateRules.VariantOf(ordinary.DungeonId) is not { } variant)
            return (ordinary, null);

        var key = parties.KeyOf(participants.Single(member => member.IsLeader).CharacterId);
        if (key.Kind != PartyKeyKind.Real || interest.Read(key) is not { } value
            || parties.FindByKey(key) is not { } roster || roster.Members.Length != participants.Count
            || participants.Any(member => !roster.Members.Any(current => current.CharacterId == member.CharacterId)))
            return (ordinary, null);

        var chance = AncientGateRules.ChancePercent(value);
        if (chance == 0 || Random.Shared.Next(1, 101) > chance)
            return (ordinary, null);

        // The alternate archive keeps its own maze and map selection. Business rules continue
        // to see the selected base dungeon for materials, progression and quests.
        var variantFacts = facts with { Intent = DungeonEntryIntent.Interactive, RequiredMazeIndex = null };
        try
        {
            var layout = await structures.ResolveAsync(variant, variantFacts, ordinary.Seed, ct).ConfigureAwait(false);
            return layout is null ? (ordinary, null) : (layout with
            {
                DungeonId = ordinary.DungeonId,
                AncientGateVariantDungeonId = variant,
                ConsumesFatigue = ordinary.ConsumesFatigue,
                EntryOnlyFatigue = ordinary.EntryOnlyFatigue,
            }, key);
        }
        catch (InvalidDataException)
        {
            return (ordinary, null);
        }
    }

    internal void CommitEncounter(DungeonRunState run)
    {
        var transaction = transactions.Current
            ?? throw new InvalidOperationException("Ancient Gate admission requires the caller's transaction.");
        transaction.RegisterAfterCommit((typeof(AncientGateEntryDomainService), run.RunId), _ =>
        {
            interest.Reset(run.PartyKey);
            return ValueTask.CompletedTask;
        });
    }
}
