using Dfo.Server.Abstractions.Content;
using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Infrastructure.Tests.Content;

public sealed class PvfStackableActionDefinitionSourceTests
{
    [SkippableFact]
    public async Task Spouse_travel_ticket_has_native_use_rules_and_a_separate_shop_price()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var action = await new PvfStackableActionDefinitionSource(provider).GetAsync(10002915, default);
        Assert.NotNull(action);
        Assert.True(action.IsReadable);
        Assert.Equal(StackableActionDefinition.PartnerTeleportAction, action.Action);
        var shopItem = await new PvfNpcShopDefinitionSource(provider).GetItemAsync(10002915, default);
        Assert.NotNull(shopItem);
        Assert.True(shopItem.IsReadable);
        Assert.Equal(new NpcShopMaterialCost(10002861, 5), Assert.Single(shopItem.Materials));
        var use = await new PvfItemUseRuleDefinitionSource(provider).GetAsync(10002915, default);
        Assert.NotNull(use);
        Assert.True(use.IsReadable);
        Assert.True(use.IsConsumedOnUse);
        Assert.Equal(1000, use.CooldownMilliseconds);
        Assert.Contains(ItemUsePlace.Village, use.Places.Places);
        Assert.Contains(ItemUsePlace.SeriaRoom, use.Places.Places);
    }

    [SkippableFact]
    public async Task Level_up_ticket_exposes_its_level_range_increment_and_hardcore_restriction()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var rule = await new PvfStackableActionDefinitionSource(provider).GetAsync(10006124, default);
        Assert.NotNull(rule);
        Assert.True(rule.IsReadable);
        Assert.Equal("[level up ticket]", rule.Action);
        Assert.Equal(1, rule.MinimumLevel);
        Assert.Equal(85, rule.MaximumLevel);
        Assert.Equal(1, rule.LevelIncrease);
        Assert.True(rule.BlockedInHardcore);
    }

    [SkippableFact]
    public async Task Batch_coupon_has_action_and_level_ceiling_independent_of_item_id()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var source = new PvfStackableActionDefinitionSource(provider);
        var rule = await source.GetAsync(10006007, CancellationToken.None);
        Assert.NotNull(rule);
        Assert.True(rule.IsReadable);
        Assert.Equal("[quest clear]", rule.Action);
        Assert.Equal(0, rule.MinimumLevel);
        Assert.Equal(84, rule.MaximumLevel);
        Assert.Same(rule, await source.GetAsync(10006007, CancellationToken.None));
        Assert.Null(await source.GetAsync(int.MaxValue, CancellationToken.None));
    }

    [SkippableFact]
    public async Task Single_quest_coupon_is_a_different_action()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var source = new PvfStackableActionDefinitionSource(provider);
        var rule = await source.GetAsync(10003230, CancellationToken.None);
        Assert.NotNull(rule);
        Assert.Equal("[quest clear coupon]", rule.Action);
    }
}
