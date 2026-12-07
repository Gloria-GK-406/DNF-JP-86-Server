using Dfo.Pvf.Tests.Support;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Infrastructure.Content;
using Dfo.Pvf.Tokens;

namespace Dfo.Server.Infrastructure.Tests.Content;

public sealed class PvfDungeonRoomDropSourceTests
{
    [SkippableFact]
    public async Task Outer_gent_room_with_an_empty_dungeon_drop_table_keeps_objects_without_loot()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var source = new PvfDungeonRoomDropSource(provider);

        var drops = await source.GetAsync(80, 57132, CancellationToken.None);

        Assert.Empty(drops);
        Assert.Same(drops, await source.GetAsync(80, 57132, CancellationToken.None));
        var objects = await source.GetObjectsAsync(57132, CancellationToken.None);
        Assert.Contains(objects, obj => obj.Code == 49009
            && obj.Id == new DungeonObjectId(DungeonObjectSection.SpecialPassive, 0));
        Assert.Equal(5, (await new PvfDungeonRoomActorSource(provider)
            .GetAsync(57132, CancellationToken.None)).Count);
    }

    [Fact]
    public void Object_identity_keeps_duplicate_templates_and_zero_action_objects()
    {
        var objects = PvfDungeonRoomDropSource.ParseOrdinaryObjects(
            ["8961", "1", "2", "0", "8961", "3", "4", "0"], 1).ToList();
        var actions = PvfDungeonRoomDropSource.ParseActions(
            ["8961", "5", "6", "0", "0", "8961", "7", "8", "0", "1",
                "[quest]", "1", "0", "0", "0", "0"], 1, objects);
        Assert.Empty(actions);
        Assert.Equal(4, objects.Count);
        Assert.Equal(4, objects.Select(o => o.Id).Distinct().Count());
        Assert.Equal([1, 3, 5, 7], objects.Select(o => o.X));
        Assert.Throws<InvalidDataException>(() => PvfDungeonRoomDropSource.ParseOrdinaryObjects(["8961"], 1));
    }

    [SkippableFact]
    public void All_A21_ordinary_object_sections_preserve_four_field_records()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var archive = provider.Archive;
        var count = 0;
        for (var file = 0; file < archive.FileCount; file++)
        {
            var entry = archive.GetEntry(file);
            if (!entry.IsScript || !archive.ResolveString(entry.NameOffset).EndsWith(".map", StringComparison.Ordinal)) continue;
            var reader = archive.OpenScript(file);
            var values = new List<string>();
            var active = false;
            while (reader.Read(out var token))
            {
                if (token.Kind == PvfTokenKind.Identifier)
                {
                    if (archive.ResolveString(token.Value) == "[passive object]") { active = true; count++; continue; }
                    if (active) break;
                }
                else if (active) values.Add(token.IsString ? archive.ResolveString(token.Value)
                    : token.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            var objects = PvfDungeonRoomDropSource.ParseOrdinaryObjects(values, file);
            Assert.Equal(values.Count / 4, objects.Count);
        }
        Assert.True(count > 0);
    }

    [SkippableFact]
    public void All_A21_map_action_sections_parse_without_losing_object_boundaries()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var archive = provider.Archive;
        var count = 0;
        for (var file = 0; file < archive.FileCount; file++)
        {
            var entry = archive.GetEntry(file);
            if (!entry.IsScript || !archive.ResolveString(entry.NameOffset).EndsWith(".map", StringComparison.Ordinal)) continue;
            var reader = archive.OpenScript(file);
            var values = new List<string>();
            var active = false;
            while (reader.Read(out var token))
            {
                if (token.Kind == PvfTokenKind.Identifier)
                {
                    if (archive.ResolveString(token.Value) == "[special passive object]") { active = true; count++; continue; }
                    if (active) break;
                }
                else if (active) values.Add(token.IsString ? archive.ResolveString(token.Value)
                    : token.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            PvfDungeonRoomDropSource.ParseActions(values, file);
        }
        Assert.Equal(5473, count);
    }

    [SkippableTheory]
    [InlineData(101, 43010, 5, 49012, 3, 3339, 3000)]
    [InlineData(102, 43105, 6, 49013, 2, 10099777, 2500)]
    [InlineData(103, 43227, 8, 49013, 2, 10099777, 2500)]
    [InlineData(103, 43265, 4, 49013, 2, 10099777, 2500)]
    public async Task Power_station_rooms_resolve_group_one_from_the_dungeon_drop_table(
        int dungeon, int map, byte objectIndex, int objectCode, int attempts, int itemId, int weight)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var source = new PvfDungeonRoomDropSource(provider);

        var drops = await source.GetAsync(dungeon, map, CancellationToken.None);
        var action = Assert.Single(drops, drop => drop.ObjectIndex == objectIndex);
        Assert.Equal(objectCode, action.ObjectCode);
        Assert.Equal(attempts, action.SpecificAttempts);
        Assert.Equal(0, action.RandomAttempts);
        Assert.Equal(-1, action.LevelOverride);
        var entry = Assert.Single(action.Entries);
        Assert.Equal(itemId, entry.ItemId);
        Assert.Equal(weight, entry.Weight);

        var groupZero = Assert.Single(drops.First(drop => drop.ObjectIndex == 0).Entries);
        Assert.Equal(3341, groupZero.ItemId);
        Assert.Equal(1500, groupZero.Weight);
    }

    [SkippableTheory]
    [InlineData(10000, 61001)]
    [InlineData(10005, 61032)]
    public async Task Tutorial_declaration_preserves_guaranteed_shoulder(int dungeon, int map)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var source = new PvfDungeonRoomDropSource(provider);
        var action = Assert.Single(await source.GetAsync(dungeon, map, CancellationToken.None));
        Assert.Equal(0, action.ObjectIndex);
        Assert.Equal(1, action.SpecificAttempts);
        Assert.Equal(0, action.RandomAttempts);
        var entry = Assert.Single(action.Entries);
        Assert.Equal(14400, entry.ItemId);
        Assert.Equal(25, entry.Durability);
        Assert.Equal(10000, entry.Weight);
    }

    [Theory]
    [InlineData(1500, 1, true)]
    [InlineData(1500, 2, false)]
    [InlineData(2000, 1, false)]
    public async Task Repeated_tables_supply_only_groups_from_a_compatible_expansion(
        int finalGroupZeroWeight, int requestedGroup, bool found)
    {
        var builder = new PvfArchiveBuilder();
        builder.AddScript("dungeon", "dungeon.lst").Int(501).Quoted("test.dgn").End();
        builder.AddScript("dungeon", "test.dgn")
            .Tag("[special passive object item]").Int(0).Int(-1).Int(1).Int(3341).Int(1500)
            .Tag("[/special passive object item]")
            .Tag("[special passive object item]").Int(0).Int(-1).Int(1).Int(3341).Int(finalGroupZeroWeight)
            .Int(1).Int(-1).Int(1).Int(3339).Int(3000)
            .Tag("[/special passive object item]").End();
        builder.AddScript("map", "map.lst").Int(5).Quoted("test.map").End();
        builder.AddScript("map", "test.map").Tag("[special passive object]")
            .Int(49012).Int(10).Int(10).Int(0).Int(1).Quoted("[item]")
            .Int(requestedGroup).Int(3).Int(-1).Int(-1).Int(-1).End();
        builder.AddScript("equipment", "equipment.lst").Int(9000).Quoted("unused.equ").End();
        var path = Path.Combine(Path.GetTempPath(), $"dungeon-drop-groups-{Guid.NewGuid():N}.pvf");
        File.WriteAllBytes(path, builder.Build());
        try
        {
            using var provider = new PvfArchiveProvider(new() { ArchivePath = path });
            var source = new PvfDungeonRoomDropSource(provider);

            Assert.Equal(1500, Assert.Single(await source.GetItemPoolAsync(501, 0, default)).Weight);
            if (found)
            {
                var action = Assert.Single(await source.GetAsync(501, 5, default));
                Assert.Equal(3339, Assert.Single(action.Entries).ItemId);
            }
            else
            {
                var failure = await Assert.ThrowsAsync<InvalidDataException>(() =>
                    source.GetAsync(501, 5, default).AsTask());
                Assert.Contains($"Dungeon 501, map 5, object 0: missing group {requestedGroup}", failure.Message);
            }
        }
        finally { File.Delete(path); }
    }

    [SkippableFact]
    public async Task Three_in_map_means_three_attempts_and_the_full_pool_is_retained()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var source = new PvfDungeonRoomDropSource(provider);
        var drops = await source.GetAsync(144, 55611, CancellationToken.None);
        var action = Assert.Single(drops);
        Assert.Equal(3, action.SpecificAttempts);
        Assert.NotEmpty(action.Entries);
        Assert.Same(drops, await source.GetAsync(144, 55611, CancellationToken.None));
    }

    [SkippableTheory]
    [InlineData(10000, 61000)] [InlineData(10005, 61030)] [InlineData(10005, 61031)]
    [InlineData(10000, int.MaxValue)]
    public async Task Rooms_without_item_actions_are_empty(int dungeon, int map)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        Assert.Empty(await new PvfDungeonRoomDropSource(provider).GetAsync(dungeon, map, CancellationToken.None));
    }

    [Fact]
    public void Zero_actions_multiple_actions_and_hellparty_keep_original_object_indices()
    {
        var values = ("7 1 2 3 0 " +
            "8 1 2 3 2 [trap] 1 2 3 4 5 [item] 0 3 2 -1 -1 " +
            "9 1 2 3 2 [hellparty] 10 50 1 11 50 1 [/hellparty] [item] 1 -1 1 -1 -1").Split(' ');
        var actions = PvfDungeonRoomDropSource.ParseActions(values, 1);
        Assert.Equal(2, actions.Count);
        Assert.Equal(new(1, 8, 1, 0, 3, 2), actions[0]);
        Assert.Equal(new(2, 9, 1, 1, 0, 1), actions[1]);
    }

    [Theory]
    [InlineData("1 2 3 4 1 [item] 0 1")]
    [InlineData("1 2 3 4 1 [unknown] 0 1 1 -1 -1")]
    [InlineData("1 2 3 4 1 [item] 0 -2 1 -1 -1")]
    [InlineData("1 2 3 4 1 [hellparty] 1 2 3")]
    public void Malformed_actions_are_not_silently_reinterpreted(string values) =>
        Assert.Contains("123", Assert.Throws<InvalidDataException>(() =>
            PvfDungeonRoomDropSource.ParseActions(values.Split(' '), 123)).Message);
}
