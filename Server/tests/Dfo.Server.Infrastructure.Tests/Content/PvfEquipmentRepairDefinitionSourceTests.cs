using Dfo.Pvf.Tests.Support;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Infrastructure.Tests.Content;

public sealed class PvfEquipmentRepairDefinitionSourceTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("[grade]")]
    [InlineData("[repair price]")]
    [InlineData("[durability]")]
    public async Task Repair_uses_root_values_and_rejects_duplicate_root_fields(string? duplicate)
    {
        var builder = new PvfArchiveBuilder();
        builder.AddScript("equipment", "equipment.lst").Int(9001).Quoted("growth.equ").End();
        var equipment = builder.AddScript("equipment", "growth.equ")
            .Tag("[grade]").Int(45).Tag("[repair price]").Int(1200).Tag("[durability]").Int(25)
            .Tag("[level linear ability]").Int(1).Int(65)
            .Tag("[grade]").Int(2).Int(64).Tag("[repair price]").Int(2000).Int(65000)
            .Tag("[/level linear ability]");
        if (duplicate is not null) equipment.Tag(duplicate).Int(1);
        equipment.End();

        var path = Path.Combine(Path.GetTempPath(), $"dfo-growth-repair-{Guid.NewGuid():N}.pvf");
        try
        {
            File.WriteAllBytes(path, builder.Build());
            using var provider = new PvfArchiveProvider(new PvfContentOptions { ArchivePath = path });
            var source = new PvfEquipmentRepairDefinitionSource(provider);
            EquipmentRepairDefinition? expected = duplicate is null ? new(1200, 45, 25) : null;
            Assert.Equal(expected, await source.GetAsync(9001, default));
        }
        finally { File.Delete(path); }
    }

    [SkippableFact]
    public async Task Observed_sword_and_archive_cost_rate_match_the_live_quote_inputs()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var source = new PvfEquipmentRepairDefinitionSource(provider);
        var sword = await source.GetAsync(101010437, default);
        Assert.NotNull(sword);
        Assert.Equal((1680, 3, (ushort)45),
            (sword.RepairPrice, sword.Grade, sword.MaxDurability));
        var rates = await source.RatesAsync(default);
        Assert.NotNull(rates);
        Assert.Equal(0.08415f, rates.Value.CostRate);
        Assert.Equal(1f, rates.Value.UpgradeRates[0]);
        var nondurableBracelet = await source.GetAsync(100310669, default);
        Assert.NotNull(nondurableBracelet);
        Assert.Equal((0, 7, (ushort)0),
            (nondurableBracelet.RepairPrice, nondurableBracelet.Grade, nondurableBracelet.MaxDurability));
        Assert.Null(await source.GetAsync(int.MaxValue, default));
    }
}
