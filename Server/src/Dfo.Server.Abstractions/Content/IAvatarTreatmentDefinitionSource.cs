using System.Collections.Immutable;
using Dfo.Server.Abstractions.Inventory;

namespace Dfo.Server.Abstractions.Content;

public sealed record AvatarOptionChangeMaterial(int Grade, bool IncludesNormal, ImmutableArray<RecipeAmount> Costs);
public sealed record AvatarTreatmentTarget(int Grade, ImmutableArray<int> Options, bool FirstColorEnabled);

public interface IAvatarTreatmentDefinitionSource
{
    ValueTask<AvatarOptionChangeMaterial?> GetOptionMaterialAsync(int itemId, CancellationToken ct);
    ValueTask<ushort?> GetDyeAsync(int itemId, CancellationToken ct);
    ValueTask<AvatarTreatmentTarget?> GetTargetAsync(int itemId, CancellationToken ct);
}
