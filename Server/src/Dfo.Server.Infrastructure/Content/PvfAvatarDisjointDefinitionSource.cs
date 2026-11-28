using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfAvatarDisjointDefinitionSource(PvfArchiveProvider provider, ICeraShopDefinitionSource items)
    : IAvatarDisjointDefinitionSource
{
    private static readonly PvfField<int> Grade = PvfField.Int32("[grade]", optional: true);
    private static readonly PvfField<IReadOnlyList<string>> ResultFiles = PvfField.Strings("[result info file list]");
    private readonly Lazy<AvatarDisjointRewardPools?> pools = new(() => ReadPools(provider.Archive));

    public async ValueTask<AvatarDisjointTemplate?> GetAvatarAsync(int itemId, CancellationToken ct)
    {
        var item = await items.GetItemAsync(itemId, ct).ConfigureAwait(false);
        if (item is not { Kind: CeraShopItemKind.Avatar, Avatar: not null }) return null;
        var archive = provider.Archive;
        var document = PvfDocument.Open(archive, item.Source).AtRoot();
        var restricted = document.Sections.Where(section => section.Name == "[impossible contents]")
            .SelectMany(section => section.Values)
            .Any(token => token.IsString
                && archive.ResolveString(token.Value).Trim().Trim('[', ']').ToLowerInvariant() is "disjoint" or "convert avatar");
        var timed = document.Sections.Any(section => section.Name is "[usable period]" or "[expiration date]"
            && (section.Values.Count != 1 || section.Values[0] is not { Kind: PvfTokenKind.Int32, Value: 0 }));
        return new(document.Read(Grade), timed, restricted);
    }

    public AvatarDisjointRewardPools? RewardPools() => pools.Value;

    private static AvatarDisjointRewardPools? ReadPools(PvfArchive archive)
    {
        var index = PvfDocument.TryOpen(archive, "etc/avatardisjointinfo.etc")?.AtRoot();
        if (index is null) return null;
        var candidates = new HashSet<int>();
        foreach (var file in index.Read(ResultFiles))
        {
            var path = "etc/" + file.Replace('\\', '/');
            var table = PvfDocument.Open(archive, path).AtRoot();
            foreach (var result in table.Sections.Where(row => row.Name == "[result info]"))
            {
                var values = result.Values;
                if (values.Count < 5 || (values.Count - 1) % 4 != 0 || values.Any(token => token.Kind != PvfTokenKind.Int32))
                    throw new InvalidDataException($"Invalid avatar disjoint result rows in PVF '{path}'.");
                // The local policy uses this table as a candidate list. It rolls its own tier and quantity.
                for (var i = 1; i < values.Count; i += 4)
                    if (values[i].Value > 0 && values[i + 1].Value > 0 && values[i + 2].Value > 0)
                        candidates.Add(values[i].Value);
            }
        }

        var paths = PvfListFile.Paths(archive, "stackable/stackable.lst", PvfListDuplicates.First, "stackable/");
        var splendid = new List<int>();
        var brilliant = new List<int>();
        var platinum = new List<int>();
        foreach (var itemId in candidates.Order())
        {
            if (!paths.TryGetValue(itemId, out var path)) continue;
            var item = PvfDocument.TryOpen(archive, path)?.AtRoot();
            var type = item?.Sections.FirstOrDefault(section => section.Name == "[stackable type]");
            if (type?.Values.FirstOrDefault() is not { IsString: true } token
                || archive.ResolveString(token.Value) != "[avatar emblem]") continue;
            switch (item!.Read(Grade))
            {
                case 2: splendid.Add(itemId); break;
                case 3: brilliant.Add(itemId); break;
                case 4: platinum.Add(itemId); break;
            }
        }
        return new(splendid.AsReadOnly(), brilliant.AsReadOnly(), platinum.AsReadOnly());
    }
}
