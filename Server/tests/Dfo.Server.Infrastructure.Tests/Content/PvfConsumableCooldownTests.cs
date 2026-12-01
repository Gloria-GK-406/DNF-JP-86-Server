using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Characters;
using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Infrastructure.Tests.Content;

public sealed class PvfConsumableCooldownTests
{
    [SkippableTheory]
    [InlineData(7434, TownDisguiseModelKind.Npc, 6, 10000)]
    [InlineData(7432, TownDisguiseModelKind.Npc, 17, 10000)]
    [InlineData(7457, TownDisguiseModelKind.Monster, 1, 10000)]
    [InlineData(490003400, TownDisguiseModelKind.Creature, 10083, 300000)]
    public async Task Actual_COS_templates_supply_the_model_and_duration(int itemId, TownDisguiseModelKind kind,
        int modelId, int cooldown)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var rule = Assert.IsType<ItemUseRule>(
            await new PvfItemUseRuleDefinitionSource(provider).GetAsync(itemId, default));
        Assert.Equal("[disguise]", rule.StackableType);
        Assert.Equal(new ItemDisguiseDefinition(new(kind, modelId), 300), rule.Disguise);
        Assert.Equal(cooldown, rule.CooldownMilliseconds);
        Assert.Contains("[string data]", rule.RootTags);
        Assert.Contains("[int data]", rule.RootTags);
    }

    [SkippableTheory]
    [InlineData(10002290)] // Missing monster model.
    [InlineData(10015150)] // Includes an upgrade-luck benefit.
    [InlineData(10002384)] // Random disguise has its own settlement.
    public async Task Actual_COS_templates_with_missing_models_or_other_effects_are_not_plain_disguises(int itemId)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var rule = Assert.IsType<ItemUseRule>(await new PvfItemUseRuleDefinitionSource(provider).GetAsync(itemId, default));
        Assert.Null(rule.Disguise);
    }

    [SkippableTheory]
    [InlineData(2600047, 900000, false)]
    [InlineData(2600053, 900000, false)]
    [InlineData(2680327, 5000, false)]
    [InlineData(10005034, 86400000, true)]
    [InlineData(10151895, 300000, true)]
    public async Task Actual_templates_use_the_last_time_and_the_third_flag(int itemId, int duration, bool persists)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var rule = Assert.IsType<Dfo.Server.Abstractions.Content.ItemUseRule>(
            await new PvfItemUseRuleDefinitionSource(provider).GetAsync(itemId, default));
        Assert.Equal(duration, rule.CooldownMilliseconds);
        Assert.Equal(persists, rule.CooldownMaintenance.PersistOnServer);
        if (itemId is 2600047 or 2600053)
        {
            Assert.Equal(100, rule.CooltimeGroup);
            Assert.True(rule.SummonsApc);
        }
        var usage = await new PvfItemUsageRuleSource(provider).GetAsync(itemId, default);
        Assert.NotNull(usage);
        Assert.Equal(duration, usage.CooldownMilliseconds);
        Assert.Equal(rule.CooldownMaintenance, usage.CooldownMaintenance);
    }
}
