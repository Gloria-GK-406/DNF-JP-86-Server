using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Parties;

namespace Dfo.Server.Application.World;

internal sealed class HellDungeonEntryDomainService(IHellDungeonEntryRuleService hellRules,
    IDungeonStructureRuleService structures, IDungeonVisitDomainService visits,
    IDungeonAdmissionDomainService admission, IDimensionDungeonDomainService ordinaryEntry,
    IPartyService parties, IPartyHellInterestDomainService interest, IDomainTransactionAccessor transactions,
    IEventManagementDomainService events, TimeProvider clock) : IHellDungeonEntryDomainService
{
    public async ValueTask<DungeonEntryAttempt> EnterRandomAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (!hellRules.CanConsiderRandomEntry(context.DungeonId, context.RequestMode, context.PracticeMode,
                context.Participants.Count))
            return await ordinaryEntry.EnterAsync(context, ct).ConfigureAwait(false);

        var key = parties.KeyOf(context.Participants[0].CharacterId);
        var chance = hellRules.RandomEntryChance(interest.Read(key) ?? 0m);
        if (chance == 0
            || parties.FindByKey(key) is not { } roster || roster.Members.Length != context.Participants.Count
            || context.Participants.Any(member => !roster.Members.Any(current => current.CharacterId == member.CharacterId)))
            return await ordinaryEntry.EnterAsync(context, ct).ConfigureAwait(false);

        var layout = await TryPrepareRandomLayoutAsync(context, chance, ct).ConfigureAwait(false);
        if (layout is null)
            return await ordinaryEntry.EnterAsync(context, ct).ConfigureAwait(false);

        var result = await admission.ExecuteAsync(context, new(),
            (receipt, token) => visits.EnterGrantedPartyAsync(context.Participants, layout, context.Facts, receipt, token),
            ct).ConfigureAwait(false);
        if (result.Entry is not null)
            ResetAfterEntry(key);
        return result;
    }

    private async ValueTask<DungeonLayout?> TryPrepareRandomLayoutAsync(DungeonEntryContext context, int chance, CancellationToken ct)
    {
        try
        {
            var definition = await structures.GetDefinitionAsync(context.DungeonId, ct).ConfigureAwait(false);
            var rules = await hellRules.RollRandomEntryAsync(context.DungeonId, definition, chance,
                Random.Shared.Next(), ct).ConfigureAwait(false);
            return rules is null ? null : await PrepareHellLayoutAsync(context, rules, ct).ConfigureAwait(false);
        }
        catch (InvalidDataException)
        {
            // The ordinary route still validates its own configuration and admission.
            return null;
        }
    }

    private void ResetAfterEntry(PartyKey key)
    {
        if (transactions.Current is not { } transaction)
            throw new InvalidOperationException("Random hell admission requires the caller's transaction.");
        transaction.RegisterAfterCommit((typeof(HellDungeonEntryDomainService), key), _ =>
        {
            interest.Reset(key);
            return ValueTask.CompletedTask;
        });
    }

    public async ValueTask<DungeonEntryAttempt> EnterManualAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (context.RequestMode != 1 || context.PracticeMode != 0)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.HellUnavailable);
        HellDungeonDefinition? rules;
        DungeonDefinition? definition;
        try
        {
            rules = await hellRules.GetRulesAsync(context.DungeonId, ct).ConfigureAwait(false);
            if (rules is not { Enabled: true }) return DungeonEntryAttempt.Refused(DungeonEntryFailure.HellUnavailable);
            definition = await structures.GetDefinitionAsync(context.DungeonId, ct).ConfigureAwait(false);
            if (definition is null) return DungeonEntryAttempt.Refused(DungeonEntryFailure.DungeonNotFound);
        }
        catch (InvalidDataException error) { return DungeonEntryAttempt.Refused(DungeonEntryFailure.HellConfigurationInvalid, error.Message); }
        var tickets = hellRules.TicketAlternatives(rules, definition.MinimumRequiredLevel);
        var friendship = await events.IsOpenAsync<FriendshipHellEvent>(clock.GetUtcNow(), ct).ConfigureAwait(false);
        var friendshipParty = friendship && context.Participants.Select(member => member.AccountId).Distinct().Take(2).Count() == 2;
        var result = await admission.ExecuteAsync(context, new()
        {
            RequiredQuestIds = rules.RequiredQuestIds,
            HellTickets = friendship ? FriendshipHellEvent.EntryTickets(rules, tickets, friendshipParty) : tickets,
            RequireMinimumLevel = true,
        }, async (receipt, token) =>
        {
            DungeonLayout? layout;
            try
            {
                layout = await PrepareHellLayoutAsync(context, rules, token, friendshipParty).ConfigureAwait(false);
            }
            catch (InvalidDataException error) { return DungeonEntryAttempt.Refused(DungeonEntryFailure.HellConfigurationInvalid, error.Message); }
            if (layout is null) return DungeonEntryAttempt.Refused(DungeonEntryFailure.HellConfigurationInvalid);
            return await visits.EnterGrantedPartyAsync(context.Participants, layout, context.Facts, receipt, token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return result.Failure == DungeonEntryFailure.ConfigurationInvalid ? result with { Failure = DungeonEntryFailure.HellConfigurationInvalid } : result;
    }

    private async ValueTask<DungeonLayout?> PrepareHellLayoutAsync(DungeonEntryContext context, HellDungeonDefinition rules,
        CancellationToken ct, bool friendshipParty = false)
    {
        var seed = Random.Shared.Next();
        var layout = await structures.ResolveTopologyAsync(context.DungeonId, context.Facts, seed, ct).ConfigureAwait(false);
        if (layout is null || await hellRules.PrepareAsync(rules, layout, seed, ct).ConfigureAwait(false) is not { } plan)
            return null;
        return await structures.PrepareLayoutAsync(layout with
        {
            Mode = new DungeonRunMode.Hell(plan with { FriendshipParty = friendshipParty }),
            StartRoomMapId = layout.StartCell == plan.Cell ? plan.MapId : layout.StartRoomMapId,
        }, ct).ConfigureAwait(false);
    }
}
