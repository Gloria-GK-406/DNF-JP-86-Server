using Dfo.Pvf.Tests.Support;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Infrastructure.Tests.Content;

public sealed class PvfEquipmentForgingContentSourceTests
{
    [SkippableTheory]
    [InlineData(10005166, 3)]
    [InlineData(10005167, 5)]
    public async Task Phoenix_fixed_tickets_preserve_their_target_list(int itemId, int level)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var source = new PvfEquipmentForgingContentSource(provider);

        var ticket = Assert.IsType<EquipmentForgingConsumable.FixedTicket>(await source.GetConsumableAsync(itemId, default));
        Assert.Equal((level, 100), (ticket.TargetLevel, ticket.SuccessPercent));
        Assert.NotNull(ticket.AllowedTargetItemIds);
        Assert.Contains(401030003, ticket.AllowedTargetItemIds);
        Assert.Contains(401030004, ticket.AllowedTargetItemIds);
        Assert.DoesNotContain(101010339, ticket.AllowedTargetItemIds);
    }

    [SkippableFact]
    public async Task A21_separate_upgrade_table_defines_weapon_material_and_probability()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var table = await new PvfEquipmentForgingContentSource(provider).GetAsync(default);
        Assert.NotNull(table);
        Assert.Equal(8, table.MaxLevel);
        Assert.Equal(10000, table.Levels[0].SuccessWeight);
        Assert.Equal(5000, table.Levels[1].SuccessWeight);
        Assert.Equal(1.11, table.Levels[1].MaterialWeight, 2);
        Assert.Equal(3326, table.MaterialsByGrade[77].ItemId);
        Assert.Equal(39, table.MaterialsByGrade[77].BaseCount);
        Assert.Equal(1, table.ItemWeightsByRarity[2]);
        var weapon = await new PvfEquipmentDefinitionSource(provider)
            .GetEquipmentAsync(101010339, default);
        Assert.NotNull(weapon);
        Assert.Equal("weapon", weapon.EquipmentType);
        Assert.Equal(77, weapon.Grade);
        Assert.Equal(2, weapon.Rarity);
        Assert.Equal((ushort?)45, weapon.MaxDurability);
    }
}
