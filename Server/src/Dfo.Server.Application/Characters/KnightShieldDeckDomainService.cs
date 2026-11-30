using System.Collections.Immutable;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Characters;

internal sealed class KnightShieldRuleService(IKnightShieldDefinitionSource definitions)
{
    // Null rejects the proposed deck. An empty result needs no quest facts.
    internal async ValueTask<ImmutableArray<int>?> RequiredClearedQuestsAsync(
        ImmutableArray<int> slots, CharacterStandingRow standing, CancellationToken ct)
    {
        if (slots.Length != KnightShieldDeck.SlotCount) return null;

        var used = new HashSet<int>();
        var requiredQuests = new List<int>();
        var career = CharacterCareer.FromPacked(KnightShieldDeck.Job, standing.GrowType);
        IReadOnlyDictionary<int, KnightShieldDefinition>? catalog = null;
        foreach (var item in slots)
        {
            if (item == 0) continue;
            catalog ??= await definitions.GetAsync(ct).ConfigureAwait(false);
            if (!used.Add(item) || !catalog.TryGetValue(item, out var shield)
                || (shield.GrowType != 0 && shield.GrowType != career.GrowType)
                || standing.Level < shield.RequiredLevel)
                return null;
            if (shield.ClearQuestId != 0) requiredQuests.Add(shield.ClearQuestId);
        }
        return [.. requiredQuests];
    }

    internal static bool Allows(ImmutableArray<int> requiredQuests, ImmutableHashSet<int> clearedQuests) =>
        requiredQuests.All(clearedQuests.Contains);
}

internal sealed class KnightShieldDeckDomainService(ICharacterTable characters,
    ICharacterShieldDeckTable decks, ICharacterQuestLogDomainService quests, KnightShieldRuleService rules)
    : IKnightShieldDeckDomainService
{
    public async ValueTask<bool> HasEquippedShieldAsync(CharacterId characterId, CancellationToken cancellationToken) =>
        (await decks.ReadAsync(characterId, cancellationToken).ConfigureAwait(false)).Count != 0;

    public ValueTask<KnightShieldEditResult> SaveAsync(SelectedSessionIdentity actor,
        ImmutableArray<int> slots, CancellationToken cancellationToken) =>
        ChangeAsync(actor, _ => slots, cancellationToken);

    public ValueTask<KnightShieldEditResult> EditAsync(SelectedSessionIdentity actor,
        KnightShieldSlotEdit edit, CancellationToken cancellationToken) =>
        ChangeAsync(actor, current => Apply(current, edit), cancellationToken);

    private async ValueTask<KnightShieldEditResult> ChangeAsync(SelectedSessionIdentity actor,
        Func<ImmutableArray<int>, ImmutableArray<int>> change, CancellationToken ct)
    {
        GameplayWriteAssertion.Writing(nameof(KnightShieldDeckDomainService));
        if (await characters.FindOwnerAsync(actor.CharacterId, ct).ConfigureAwait(false) != actor.AccountId
            || await characters.FindStandingAsync(actor.CharacterId, ct).ConfigureAwait(false)
                is not { Job: KnightShieldDeck.Job } standing)
            return KnightShieldEditResult.Unavailable;

        var current = new int[KnightShieldDeck.SlotCount];
        foreach (var row in await decks.ReadAsync(actor.CharacterId, ct).ConfigureAwait(false))
        {
            if (!IsSlot(row.SlotIndex) || row.ShieldItemId <= 0)
                throw new InvalidDataException("Knight Shield state is out of range.");
            current[row.SlotIndex] = row.ShieldItemId;
        }

        var existing = ImmutableArray.CreateRange(current);
        var requested = change(existing);
        if (await rules.RequiredClearedQuestsAsync(requested, standing, ct).ConfigureAwait(false)
            is not { } requiredQuests)
            return new(false, existing);

        if (!requiredQuests.IsEmpty)
        {
            var cleared = await quests.LogOf(actor.AccountId, actor.CharacterId).ClearedAsync(ct).ConfigureAwait(false);
            var clearedQuests = cleared.Select(quest => quest.QuestId).ToImmutableHashSet();
            if (!KnightShieldRuleService.Allows(requiredQuests, clearedQuests))
                return new(false, existing);
        }

        if (!requested.AsSpan().SequenceEqual(existing.AsSpan()))
        {
            var rows = new List<ShieldSlotRow>();
            for (var slot = 0; slot < requested.Length; slot++)
                if (requested[slot] != 0) rows.Add(new(slot, requested[slot]));
            await decks.ReplaceAsync(actor.CharacterId, rows, ct).ConfigureAwait(false);
        }
        return new(true, requested);
    }

    private static ImmutableArray<int> Apply(ImmutableArray<int> current, KnightShieldSlotEdit edit) => edit switch
    {
        KnightShieldSlotEdit.Equip(var slot, var item) when IsSlot(slot) && item > 0 =>
            current.SetItem(slot, item),
        KnightShieldSlotEdit.Clear(var slot) when IsSlot(slot) && current[slot] != 0 =>
            current.SetItem(slot, 0),
        KnightShieldSlotEdit.Swap(var source, var destination) when IsSlot(source) && IsSlot(destination) && current[source] != 0 =>
            current.SetItem(source, current[destination]).SetItem(destination, current[source]),
        _ => []
    };

    private static bool IsSlot(int index) => (uint)index < KnightShieldDeck.SlotCount;
}
