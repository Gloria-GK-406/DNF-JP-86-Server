using System.Collections.Immutable;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfAvatarConversionDefinitionSource(PvfArchiveProvider provider,
    ICeraShopDefinitionSource items, IAvatarCompoundDefinitionSource avatars) : IAvatarConversionDefinitionSource
{
    private static readonly (string Tag, string EquipmentType)[] Parts =
    [
        ("[hat avatar]", "hat avatar"), ("[hair avatar]", "hair avatar"), ("[face avatar]", "face avatar"),
        ("[neck avatar]", "breast avatar"), ("[coat avatar]", "coat avatar"), ("[pants avatar]", "pants avatar"),
        ("[belt avatar]", "waist avatar"), ("[shoes avatar]", "shoes avatar"),
    ];
    private static readonly PvfField<string> Job = PvfField.String("[character type]");
    private static readonly PvfField<int> Grade = PvfField.Int32("[grade]");
    private static readonly PvfField<string> AttachType = PvfField.String("[attach type]", optional: true);
    private static readonly PvfField<IReadOnlyList<string>> Categories = PvfField.Strings("[item category]", optional: true);
    private static readonly PvfField<int> Functions = PvfField.Int32("[avatar func filter]", optional: true);
    private readonly Lazy<Dictionary<(QuestJobRequirement Job, string Part), AvatarConversionPart>> definitions =
        new(() => Parse(provider));

    public AvatarConversionPart? FindPart(QuestJobRequirement job, string equipmentType) =>
        definitions.Value.GetValueOrDefault((job, equipmentType));

    public async ValueTask<AvatarConversionItem?> FindItemAsync(int templateId, CancellationToken ct)
    {
        if (await avatars.ItemAsync(templateId, ct).ConfigureAwait(false) is not { } avatar
            || await items.GetItemAsync(templateId, ct).ConfigureAwait(false) is not { Kind: CeraShopItemKind.Avatar } item
            || PvfDocument.TryOpen(provider.Archive, item.Source, PvfPreamble.Ignore) is not { } document)
            return null;

        var root = document.AtRoot();
        var attach = root.TryRead(AttachType, out var value) ? value : null;
        var clone = root.TryRead(Categories, out var categories) && categories.Contains("clear avatar", StringComparer.Ordinal);
        var enabled = !root.TryRead(Functions, out var flags) || (flags & 1) != 0;
        return new(avatar, clone, attach == "[trade]", attach is null or "[free]", enabled);
    }

    private static Dictionary<(QuestJobRequirement, string), AvatarConversionPart> Parse(PvfArchiveProvider provider)
    {
        var archive = provider.Archive;
        var parts = new Dictionary<(QuestJobRequirement, string), AvatarConversionPart>();
        if (archive.FindFile("etc/conversionavatar.etc") < 0) return parts;

        foreach (var path in PvfListFile.Paths(archive, "etc/conversionavatar.etc", prefix: "etc/").Values)
        {
            if (PvfDocument.TryOpen(archive, path, PvfPreamble.Ignore) is not { } document) continue;
            var root = document.AtRoot();
            if (!root.TryRead(Job, out var jobToken) || !root.TryRead(Grade, out var grade) || grade != 3) continue;
            var job = ArchiveJobFamilyTokens.Resolve(jobToken);
            if (job is QuestJobRequirement.Unrecognized or QuestJobRequirement.Any) continue;

            foreach (var (tag, equipmentType) in Parts)
            {
                var rows = document.Sections.Where(section => section.Name == tag).ToArray();
                if (rows is not [var row] || row.Values.Count < 3 || row.Values.Count % 2 == 0
                    || row.Values.Any(token => token.Kind != PvfTokenKind.Int32 || token.Value <= 0))
                    continue;
                var clone = row.Values[0].Value;
                var rare = ImmutableArray.CreateBuilder<AvatarCompoundWeightedItem>((row.Values.Count - 1) / 2);
                for (var i = 1; i < row.Values.Count; i += 2)
                    rare.Add(new(row.Values[i].Value, row.Values[i + 1].Value));
                var entries = rare.MoveToImmutable();
                if (entries.Any(entry => entry.ItemId == clone)
                    || entries.Select(entry => entry.ItemId).Distinct().Count() != entries.Length)
                    continue;
                parts.Add((job, equipmentType), new(equipmentType, grade, clone, entries));
            }
        }
        return parts;
    }
}
