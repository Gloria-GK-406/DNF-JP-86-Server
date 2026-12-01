using Dfo.Server.Abstractions.Content;
using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Infrastructure.Tests.Content;

public sealed class PvfNpcFavorDefinitionSourceTests
{
    [SkippableFact]
    public async Task Current_archive_declares_crystal_gifts_and_places_Linus_in_town()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var gifts = Assert.IsType<NpcFavorGiftContent>(new PvfNpcFavorDefinitionSource(provider).Gifts());
        Assert.Equal(20, gifts.MinimumLevel);
        Assert.Equal(100, gifts.ItemCount);
        Assert.Equal(5, gifts.DailyLimit);
        Assert.Equal(6, gifts.Gifts.Count);
        Assert.Equal(new NpcGiftPointRange(100, 300), gifts.Gifts[3037]);
        Assert.Equal(40_000, gifts.PointCaps[1]);
        Assert.Equal(110_000, gifts.PointCaps[78]);
        Assert.Equal(11, gifts.SharedNpcIds[312]);
        Assert.Equal(30_000, Assert.Single(gifts.DyeUnlockPoints).Value);
        Assert.Equal(48, gifts.DyePaletteIds.Count);
        Assert.Contains((byte)0, gifts.DyePaletteIds);
        Assert.Contains((byte)47, gifts.DyePaletteIds);

        var towns = new PvfTownDefinitionSource(provider);
        var locations = new List<(int Town, int Area)>();
        foreach (var town in await towns.GetAllAsync(default))
        {
            foreach (var area in town.Areas)
            {
                if ((await towns.GetNpcIdsAsync(area.MapPath, default)).Contains(1))
                    locations.Add((town.TownId, area.AreaId));
            }
        }
        Assert.NotEmpty(locations);
    }

    [SkippableFact]
    public async Task Underfoot_inn_places_Seria_through_both_imported_maps()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var towns = new PvfTownDefinitionSource(provider);
        var underfoot = await towns.GetAsync(2, default);
        var gate = Assert.IsType<TownAreaDefinition>(underfoot?.Gate);
        var npcs = await towns.GetNpcIdsAsync(gate.MapPath, default);
        Assert.Contains(2, npcs);
        Assert.DoesNotContain(20212, npcs);
    }
}
