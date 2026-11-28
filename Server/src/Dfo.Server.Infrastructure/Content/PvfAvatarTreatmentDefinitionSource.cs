using System.Collections.Immutable;
using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfAvatarTreatmentDefinitionSource(PvfArchiveProvider provider,
    ICeraShopDefinitionSource items) : IAvatarTreatmentDefinitionSource
{
    private static readonly PvfField<int> Grade = PvfField.Int32("[grade]", optional: true);
    private static readonly PvfField<int> DyeType = PvfField.Int32("[dye type]", optional: true);
    private static readonly PvfField<IReadOnlyList<int>> DyeInfo = PvfField.Int32List("[dye info]", optional: true);
    private static readonly PvfField<IReadOnlyList<int>> EnableDye = PvfField.Int32List("[enable dye]", optional: true);
    private static readonly PvfField<IReadOnlyList<int>> NeedMaterial = PvfField.Int32List("[need material]", optional: true);
    private static readonly PvfField<IReadOnlyList<PvfToken>> OptionChange = PvfField.Tokens("[avatar select ability change]", optional: true);
    private static readonly PvfField<IReadOnlyList<PvfToken>> StackableType = PvfField.Tokens("[stackable type]", optional: true);
    private static readonly PvfField<IReadOnlyList<string>> Jobs = PvfField.Strings("[usable job]", optional: true);
    private static readonly PvfField<int> Level = PvfField.Int32("[minimum level]", optional: true);

    public async ValueTask<AvatarOptionChangeMaterial?> GetOptionMaterialAsync(int itemId, CancellationToken ct)
    {
        var document = await GetMaterialAsync(itemId, "[etc]", ct).ConfigureAwait(false);
        if (document is null) return null;
        var root = document.AtRoot();
        if (!root.TryRead(OptionChange, out var change)
            || change is not [var job, var part, { Kind: PvfTokenKind.Int32 } grade, { Kind: PvfTokenKind.Int32 } includesNormal]
            || !Is(job, "[all]") || !Is(part, "[all]")
            || (grade.Value, includesNormal.Value) is not ((2, 1) or (3, 0))
            || document.Sections.Any(section => section.Name is "[usable avatar index]" or "[avatar select ability except]"))
            return null;

        var costs = ImmutableArray.CreateBuilder<RecipeAmount>();
        if (root.TryRead(NeedMaterial, out var values))
        {
            if (values.Count == 0 || values.Count % 2 != 0) return null;
            for (var index = 0; index < values.Count; index += 2)
            {
                if (values[index] <= 0 || values[index] == itemId || values[index + 1] <= 0) return null;
                costs.Add(new(values[index], values[index + 1]));
            }
        }
        return new(grade.Value, includesNormal.Value == 1, costs.ToImmutable());
    }

    public async ValueTask<ushort?> GetDyeAsync(int itemId, CancellationToken ct)
    {
        var document = await GetMaterialAsync(itemId, "[dye]", ct).ConfigureAwait(false);
        if (document is null) return null;
        var root = document.AtRoot();
        return root.Read(DyeType) == 1 && !document.Sections.Any(section => section.Name == "[need material]")
            && root.TryRead(DyeInfo, out var colors)
            && colors is [>= 0 and <= short.MaxValue, 1000] ? (ushort)colors[0] : null;
    }

    public async ValueTask<AvatarTreatmentTarget?> GetTargetAsync(int itemId, CancellationToken ct)
    {
        var item = await items.GetItemAsync(itemId, ct).ConfigureAwait(false);
        if (item is not { Kind: CeraShopItemKind.Avatar, Avatar: { } avatar }) return null;
        var document = PvfDocument.TryOpen(provider.Archive, item.Source, PvfPreamble.Ignore);
        if (document is null) return null;
        var root = document.AtRoot();
        return new(root.Read(Grade), avatar.SelectableAbilities,
            root.TryRead(EnableDye, out var enabled) && enabled is [1, 0]);
    }

    private async ValueTask<PvfDocument?> GetMaterialAsync(int itemId, string type, CancellationToken ct)
    {
        var item = await items.GetItemAsync(itemId, ct).ConfigureAwait(false);
        if (item is not { Kind: CeraShopItemKind.Stackable }) return null;
        var document = PvfDocument.TryOpen(provider.Archive, item.Source, PvfPreamble.Ignore);
        if (document is null) return null;
        var root = document.AtRoot();
        if (!root.TryRead(StackableType, out var tokens)
            || tokens is not [var kind, { Kind: PvfTokenKind.Int32, Value: 0 }] || !Is(kind, type)
            || root.TryRead(Jobs, out var jobs) && jobs is not ["[all]"]
            || root.Read(Level) is < 0 or > 1
            || document.Sections.Any(section => section.Name is "[action type]" or "[cool time]" or "[cooltime maintenance]"))
            return null;
        return document;
    }

    private bool Is(PvfToken token, string text) => token.IsString && provider.Archive.ResolveString(token.Value) == text;
}
