using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed class EmblemOperationRuleService(IEmblemDefinitionSource emblems,
    IPackageOpeningRuleService packages)
{
    public ValueTask<int?> GradeAsync(int itemId, CancellationToken ct) =>
        emblems.FindEmblemGradeAsync(itemId, ct);

    public async ValueTask<OpeningReward?> DrawAsync(int grade, int count, CancellationToken ct)
    {
        if (emblems.FindCompoundBooster(grade, count) is not { } booster)
            return null;

        try
        {
            var definition = await packages.DefinitionAsync(booster, OpeningPackageKind.Package, ct).ConfigureAwait(false);
            if (definition is not { Kind: OpeningPackageKind.Package, FixedRewards.IsEmpty: true,
                Pools: [{ Draws: 1, Job: null }] })
                return null;
            var rewards = packages.Roll(definition, OpeningDraw.Plain, Random.Shared.Next());
            return rewards is [var reward] ? reward : null;
        }
        catch (OpeningRejectedException)
        {
            return null;
        }
    }

    public async ValueTask<EmblemOperationRejection?> RejectCollectionAsync(int boxId, ItemSnapshot target,
        CancellationToken ct)
    {
        if (await emblems.FindCollectorGradeAsync(boxId, ct).ConfigureAwait(false) is not { } grade)
            return EmblemOperationRejection.Invalid;
        if (target.EmblemSocketCount != 2 || target.EmblemId1 <= 0 || target.EmblemId2 <= 0)
            return EmblemOperationRejection.EmptySockets;

        var first = await GradeAsync(target.EmblemId1, ct).ConfigureAwait(false);
        var second = await GradeAsync(target.EmblemId2, ct).ConfigureAwait(false);
        if (first != second) return EmblemOperationRejection.DifferentGrades;
        return first == grade ? null : EmblemOperationRejection.Invalid;
    }

    public static bool IsAvailable(ItemSnapshot item, DateTimeOffset now) =>
        !item.IsMirror && item.EquipmentLockId == 0 && item.SortLockFlag == 0 && !item.Lifetime.IsExpired(now);
}
