using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.World;

internal sealed class HellDungeonEntryRuleService(IHellDungeonDefinitionSource source, IDungeonRoomActorSource roomActors,
    IItemPlacementRuleService items) : IHellDungeonEntryRuleService
{
    private const int FriendshipCoinItemId = 490000707;
    private const int SoloFriendshipCoinCost = 8;
    private const int FriendshipClearCoinReward = 1;

    public ValueTask<HellDungeonDefinition?> GetRulesAsync(int dungeonId, CancellationToken token) =>
        source.GetAsync(dungeonId, token);

    public bool CanConsiderRandomEntry(int dungeonId, byte requestMode, byte practiceMode, int participantCount) =>
        requestMode == 0 && practiceMode == 0 && RandomHellRules.Supports(dungeonId, participantCount);

    public int RandomEntryChance(decimal interest) => RandomHellRules.ChancePercent(interest);

    public async ValueTask<HellDungeonDefinition?> RollRandomEntryAsync(int dungeonId, DungeonDefinition? definition,
        int chance, int seed, CancellationToken cancellationToken)
    {
        if (definition is not { BasisLevel: >= RandomHellRules.MinimumDungeonLevel, ConsumesFatigue: true }
            || await GetRulesAsync(dungeonId, cancellationToken).ConfigureAwait(false) is not { Enabled: true } rules)
            return null;

        return RandomHellRules.Hits(chance, seed) ? rules : null;
    }

    public IReadOnlyList<HellTicketAlternative> TicketAlternatives(HellDungeonDefinition rules, byte minimumLevel,
        bool friendshipOpen, bool hasMultipleAccounts)
    {
        // Upstream admission convention, not a PVF-defined count. See Document/tasks/manual-hell-entry/implementation.md.
        var count = minimumLevel <= 44 ? 0 : (40 * minimumLevel - 1800) / 100 + 10;
        if (count <= 0) return [];

        var discount = friendshipOpen && hasMultipleAccounts;
        var invitationCount = discount ? (count + 1) / 2 : count;
        var freePasses = rules.FreePasses.Where(ticket => ticket.ItemId > 0 && ticket.Count > 0).ToImmutableArray();
        var invitations = rules.TicketIds.Where(id => id > 0)
            .Select(id => new HellTicketAlternative(id, invitationCount)).ToImmutableArray();
        if (!friendshipOpen || freePasses.IsEmpty && invitations.IsEmpty)
            return [.. freePasses, .. invitations];

        var coins = new HellTicketAlternative(FriendshipCoinItemId,
            discount ? SoloFriendshipCoinCost / 2 : SoloFriendshipCoinCost);
        return [.. freePasses, coins, .. invitations];
    }

    public async ValueTask<bool> HasUsableFriendshipCoinAsync(CancellationToken cancellationToken) =>
        await items.PlacementForAsync(FriendshipCoinItemId, cancellationToken).ConfigureAwait(false) is
            { WorldClass: ItemWorldClass.Interchangeable, Destination.Space: BusinessInventorySpace.Material };

    public ItemDeliveryGrant? FriendshipClearReward(DungeonRunState run, AccountId account, CharacterId character)
    {
        if (run.Layout.Mode is not DungeonRunMode.Hell { Plan.FriendshipParty: true }
            || run.Layout.IsPractice || !run.ClearOpen || !run.HellPartyDefeated
            || run.ClearParticipants.Select(member => member.AccountId).Distinct().Take(2).Count() < 2
            || !run.ClearParticipants.Any(member => member.CharacterId == character && member.AccountId == account))
            return null;

        return new(FriendshipCoinItemId, FriendshipClearCoinReward);
    }

    public async ValueTask<HellEntryPlan?> PrepareAsync(HellDungeonDefinition rules, DungeonLayout layout,
        int seed, CancellationToken token)
    {
        if (!rules.Enabled || !rules.Rooms.TryGetValue(layout.MazeIndex, out var room)
            || !layout.Cells.ContainsKey(room.Cell) || room.MapId <= 0) return null;
        var party = await source.GetPartyAsync(token).ConfigureAwait(false);
        var random = new Random(seed);
        var difficulties = party.ManualDifficulties.Where(x => x.Weight > 0).ToArray();
        if (difficulties.Length == 0) return null;
        var difficulty = Pick(difficulties, x => x.Weight, random).Difficulty;
        var groups = party.Groups.Where(x => x.Difficulty == difficulty && x.Actors.Count > 0)
            .ToDictionary(x => x.Index);
        var actors = ImmutableArray.CreateBuilder<HellEntryActor>();
        foreach (var wave in room.Groups.Where(x => x.Weight > 0 && groups.ContainsKey(x.GroupIndex))
                     .GroupBy(x => x.Order).OrderBy(x => x.Key))
        {
            var picked = Pick(wave.ToArray(), x => x.Weight, random);
            actors.AddRange(groups[picked.GroupIndex].Actors.Select(actor => new HellEntryActor(picked.Order,
                picked.GroupIndex, actor with { Level = layout.LevelOf(actor.Level) })));
        }
        var ordinaryCount = (await roomActors.GetAsync(room.MapId, token).ConfigureAwait(false)).Count;
        return actors.Count == 0 || ordinaryCount + actors.Count > byte.MaxValue ? null
            : new HellEntryPlan(difficulty, room.Cell, room.MapId, actors.ToImmutable());
    }

    private static T Pick<T>(IReadOnlyList<T> values, Func<T, int> weight, Random random)
    {
        var draw = random.NextInt64(values.Sum(x => (long)weight(x)));
        foreach (var value in values)
        {
            draw -= weight(value);
            if (draw < 0) return value;
        }
        throw new InvalidOperationException("Positive weighted choices must select a value.");
    }
}
