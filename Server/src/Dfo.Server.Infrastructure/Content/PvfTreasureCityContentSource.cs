using System.Collections.Immutable;
using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfTreasureCityContentSource(PvfArchiveProvider provider, IDungeonDefinitionSource dungeons,
    ITownDefinitionSource towns) : ITreasureCityContentSource
{
    private static readonly PvfField<IReadOnlyList<int>> Reward = PvfField.Int32List("[clear reward item]");
    private static readonly PvfField<IReadOnlyList<PvfToken>> Npcs = PvfField.Tokens("[NPC]", optional: true);
    private static readonly PvfField<IReadOnlyList<PvfToken>> Role = PvfField.Tokens("[role]");
    private static readonly PvfField<int> ShopOwner = PvfField.Int32("[NPC]", minimum: 1);

    public async ValueTask<TreasureCityDefinition?> ReadAsync(int dungeonId, int townId, int worldMapId, CancellationToken ct)
    {
        if (!provider.IsConfigured) return null;
        var dungeon = await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false);
        if (dungeon is null) return null;
        var town = await towns.GetAsync(townId, ct).ConfigureAwait(false);
        var gates = town?.Areas.Where(area => area.Kind == TownAreaKind.DungeonGate && area.Operand1 == worldMapId)
            .Select(area => area.AreaId).ToImmutableHashSet() ?? [];
        var archive = provider.Archive;
        var reward = PvfDocument.Open(archive, dungeon.ArchivePath).Read(Reward);
        if (gates.IsEmpty || reward is not [> 0, > 0] || dungeon.RequiredItems is not [{ Consume: true, Count: 1 }])
            throw new InvalidDataException("Treasure City requires a town gate, one consumable ticket and one clear reward.");

        var mapPaths = PvfListFile.Paths(archive, "map/map.lst", PvfListDuplicates.First);
        var npcPaths = PvfListFile.Paths(archive, "npc/npc.lst", PvfListDuplicates.First);
        var shopPaths = PvfListFile.Paths(archive, "itemshop/itemshop.lst", PvfListDuplicates.First);
        var merchants = ImmutableDictionary.CreateBuilder<int, TreasureCityMerchant>();
        foreach (var id in dungeon.Mazes.SelectMany(maze => maze.Cells.Values)
            .SelectMany(cell => cell.MapCandidates).Distinct())
        {
            ct.ThrowIfCancellationRequested();
            if (!mapPaths.TryGetValue(id, out var mapPath))
                throw new InvalidDataException($"Treasure City map {id} is absent from the map list.");
            var path = "map/" + mapPath;
            var npcs = PvfDocument.Open(archive, path).Read(Npcs) ?? [];
            if (npcs.Count % 5 != 0)
                throw new InvalidDataException($"Unsupported Treasure City NPC declaration in {path}.");
            foreach (var row in npcs.Chunk(5))
            {
                if (row[0].Kind != PvfTokenKind.Int32 || !npcPaths.TryGetValue(row[0].Value, out var npcPath)
                    || !npcPath.StartsWith("chn_gold_man_", StringComparison.OrdinalIgnoreCase))
                    continue;
                var npc = PvfDocument.Open(archive, "npc/" + npcPath).Read(Role);
                if (npc is not [{ IsString: true } shopRole, { Kind: PvfTokenKind.Int32 } shop]
                    || archive.ResolveString(shopRole.Value) != "[item shop]"
                    || !shopPaths.TryGetValue(shop.Value, out var shopPath))
                    throw new InvalidDataException($"Missing Treasure City shop role in {npcPath}.");
                var owner = PvfDocument.Open(archive, "itemshop/" + shopPath).Read(ShopOwner);
                if (!merchants.TryAdd(id, new(row[0].Value, shop.Value, owner)))
                    throw new InvalidDataException($"More than one Treasure City merchant in {path}.");
            }
        }
        if (merchants.Count == 0)
            throw new InvalidDataException("Treasure City declares no room merchants.");
        return new(dungeon, gates, merchants.ToImmutable(), new(reward[0], reward[1]));
    }
}
