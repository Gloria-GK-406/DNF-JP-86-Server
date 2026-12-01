using System.Collections.Frozen;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.World;

internal sealed record EpicPieceShopOptions
{
    public const decimal DefaultAppearanceChancePercent = 3m;
    public int AppearanceBasisPoints { get; }

    public EpicPieceShopOptions(decimal appearanceChancePercent)
    {
        if (appearanceChancePercent is < 0 or > 100 || appearanceChancePercent != decimal.Round(appearanceChancePercent, 2))
            throw new ArgumentOutOfRangeException(nameof(appearanceChancePercent), "Use 0–100 percent with at most two decimal places.");
        AppearanceBasisPoints = (int)(appearanceChancePercent * 100);
    }
}

internal sealed class EpicPieceShopRuleService : IContentWarmup
{
    private readonly IEpicPieceShopContentSource content;
    private readonly EpicPieceShopOptions options;
    private readonly Lazy<Task<FrozenDictionary<int, Candidate>>> catalog;

    public EpicPieceShopRuleService(IEpicPieceShopContentSource content, IEpicBookRuleService book,
        IEquipmentDefinitionSource equipment, EpicPieceShopOptions options, ILogger<EpicPieceShopRuleService> logger)
    {
        this.content = content;
        this.options = options;
        catalog = new(() => LoadAsync(book, equipment, logger));
    }

    public string Name => "epic-piece-shop";
    public EpicPieceShopTerms? Terms => content.Read();

    public bool RollAppearance() => options.AppearanceBasisPoints > 0 && Terms is not null
        && Random.Shared.Next(10_000) < options.AppearanceBasisPoints;

    public async ValueTask<int> WarmAsync(CancellationToken cancellationToken) => Terms is null
        ? 0 : (await catalog.Value.WaitAsync(cancellationToken).ConfigureAwait(false)).Count;

    public async ValueTask<ImmutableArray<int>> DrawAsync(EpicPieceShopTerms terms, int targetPieceId,
        ImmutableArray<int> previous, CancellationToken ct)
    {
        var entries = await catalog.Value.WaitAsync(ct).ConfigureAwait(false);
        if (!entries.TryGetValue(targetPieceId, out var target)) return [];

        var candidates = entries.Values.Where(x => x.PieceId != targetPieceId);
        var same = ClosestPool(candidates.Where(x => x.Group == target.Group), target.Level, terms.SameTypeKinds);
        var other = ClosestPool(candidates.Where(x => x.Group != target.Group), target.Level, terms.OtherTypeKinds);
        if (same.Length < terms.SameTypeKinds || other.Length < terms.OtherTypeKinds) return [];

        Random.Shared.Shuffle(same.AsSpan());
        Random.Shared.Shuffle(other.AsSpan());
        var selected = same.Take(terms.SameTypeKinds).Concat(other.Take(terms.OtherTypeKinds)).ToArray();
        if (!previous.IsDefaultOrEmpty && selected.All(previous.Contains))
        {
            // A new quote should change at least one row. The unused part of either shuffled pool
            // supplies a replacement while preserving its category count.
            if (same.Length > terms.SameTypeKinds) selected[0] = same[terms.SameTypeKinds];
            else if (other.Length > terms.OtherTypeKinds) selected[terms.SameTypeKinds] = other[terms.OtherTypeKinds];
            else return [];
        }
        return [.. selected];
    }

    private static int[] ClosestPool(IEnumerable<Candidate> candidates, int targetLevel, int kinds)
    {
        var pool = candidates.OrderBy(x => Math.Abs(x.Level - targetLevel)).ToArray();
        if (pool.Length < kinds) return [];

        // Only widen a category when the target's own level cannot fill it.
        var levelDistance = Math.Abs(pool[kinds - 1].Level - targetLevel);
        return pool.TakeWhile(x => Math.Abs(x.Level - targetLevel) <= levelDistance)
            .Select(x => x.PieceId).ToArray();
    }

    private static async Task<FrozenDictionary<int, Candidate>> LoadAsync(IEpicBookRuleService book,
        IEquipmentDefinitionSource equipment, ILogger<EpicPieceShopRuleService> logger)
    {
        var entries = new Dictionary<int, Candidate>();
        foreach (var piece in book.Catalog())
        {
            try
            {
                if (await equipment.GetEquipmentAsync(piece.EquipmentId, CancellationToken.None).ConfigureAwait(false) is { } item
                    && GroupOf(item.EquipmentType) is { } group)
                    entries.Add(piece.PieceId, new(piece.PieceId, item.MinimumLevel, group));
            }
            catch (InvalidDataException error)
            {
                logger.LogWarning(error, "Epic piece {PieceId} has an invalid equipment definition {EquipmentId}.",
                    piece.PieceId, piece.EquipmentId);
            }
        }
        return entries.ToFrozenDictionary();
    }

    private static EquipmentGroup? GroupOf(string type) => type switch
    {
        "weapon" => EquipmentGroup.Weapon,
        "coat" or "shoulder" or "pants" or "shoes" or "waist" => EquipmentGroup.Armor,
        "amulet" or "wrist" or "ring" => EquipmentGroup.Accessory,
        "support" or "magic stone" or "earring" => EquipmentGroup.Special,
        _ => null,
    };

    private enum EquipmentGroup { Weapon, Armor, Accessory, Special }
    private sealed record Candidate(int PieceId, int Level, EquipmentGroup Group);
}
