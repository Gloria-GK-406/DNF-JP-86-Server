using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.ExpertJobs;

namespace Dfo.Server.Infrastructure.Content;

internal sealed partial class PvfEquipmentEnchantContentSource
{
    private static readonly PvfField<int> CardBinderType = PvfField.Int32("[monstercard bind]", optional: true);
    private static readonly PvfField<IReadOnlyList<int>> CardBinderRates = PvfField.Int32List("[monstercard bind info]", optional: true);
    private static readonly PvfField<IReadOnlyList<int>> CardBinderPool = PvfField.Int32List("[monstercard bind list]", optional: true);
    private MonsterCardCompoundDefinition? cardCompound;

    public ValueTask<MonsterCardCompoundDefinition?> GetCompoundDefinitionAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
            return ValueTask.FromResult(cardCompound ??= ReadCardCompound());
    }

    public ValueTask<int?> GetBinderTypeAsync(int itemId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            var archive = provider.Archive;
            StackablesIndex(archive);
            var type = stackables.TryGetValue(itemId, out var relative)
                && PvfDocument.TryOpen(archive, "stackable/" + relative, PvfPreamble.Ignore)?.AtRoot() is { } binder
                ? PvfSections.SingleInt32(archive, binder.Sections, CardBinderType, PvfRepeats.AsUndeclared, "card binder")
                : null;
            return ValueTask.FromResult(type);
        }
    }

    public ValueTask<int?> GetMaterialRarityAsync(int itemId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
            return ValueTask.FromResult(GetCachedMonsterCard(itemId)?.Rarity);
    }

    private MonsterCardCompoundDefinition? ReadCardCompound()
    {
        var archive = provider.Archive;
        if (PvfExpertJobDefinitionSource.DefinitionPath(archive, ExpertJobType.Enchanter) is not { } path
            || PvfDocument.TryOpen(archive, path)?.AtRoot() is not { } doc
            || !doc.TryRead(CardBinderRates, out var rateRows) || rateRows.Count == 0
            || !doc.TryRead(CardBinderPool, out var poolRows) || poolRows.Count == 0)
            return null;

        if (rateRows.Count % 3 != 0 || poolRows.Count % 3 != 0)
            throw new InvalidDataException($"Invalid monster card compound rows in '{path}'.");

        var rates = new Dictionary<int, MonsterCardCompoundRate>();
        foreach (var row in rateRows.Chunk(3))
        {
            if (row[0] < 0 || row[1] < 0 || row[2] < 0 || !rates.TryAdd(row[0], new(row[1], row[2])))
                throw new InvalidDataException($"Invalid monster card binder type or rates in '{path}'.");
        }

        var pools = poolRows.Chunk(3)
            .Where(row => row[0] > 0 && row[1] is >= 0 and <= 3 && row[2] > 0
                && GetCachedMonsterCard(row[0])?.Rarity == row[1])
            .GroupBy(row => row[1])
            .ToDictionary(group => group.Key, group => (IReadOnlyList<MonsterCardCompoundCandidate>)group
                .Select(row => new MonsterCardCompoundCandidate(row[0], row[2])).ToArray());

        return new(rates, pools);
    }
}
