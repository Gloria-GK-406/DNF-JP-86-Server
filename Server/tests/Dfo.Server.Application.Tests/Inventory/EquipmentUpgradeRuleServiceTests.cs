using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dfo.Server.Application.Tests.Inventory;

[Trait("Category", "Unit")]
public sealed class EquipmentUpgradeRuleServiceTests
{
    [Theory]
    [InlineData(5000, 499, false)]
    [InlineData(5000, 500, true)]
    [InlineData(4000, 0, true)]
    public async Task Reinforcement_takes_the_best_potion_in_each_group_and_adds_independent_bonuses(
        int failureWeight, int draw, bool succeeds)
    {
        var rules = Rules(new(80, 82, 2, "weapon", null), failureWeight);
        var quote = await rules.QuoteReinforcementAsync(Piece(), default);
        var rule = Assert.IsAssignableFrom<IEquipmentReinforcementRule>(quote.Rule);

        Assert.True(rule.CanUseChanceBenefits);
        Assert.Equal(succeeds, rule.TryReinforce(draw,
        [
            EquipmentUpgradeRuleService.PotionChanceBenefit(new("Secret potion", 1000, IsCrystal: false)),
            EquipmentUpgradeRuleService.PotionChanceBenefit(new("Stronger secret potion", 2500, IsCrystal: false)),
            EquipmentUpgradeRuleService.PotionChanceBenefit(new("Crystal", 1500, IsCrystal: true)),
            new EquipmentReinforcementChanceBenefit(500),
        ]));
    }

    [Theory]
    [InlineData(EquipmentUpgradeKind.Reinforcement, false, EquipmentReinforcementRejection.None)]
    [InlineData(EquipmentUpgradeKind.Amplification, false, EquipmentReinforcementRejection.InvalidRequest)]
    [InlineData(EquipmentUpgradeKind.Reinforcement, true, EquipmentReinforcementRejection.InvalidRequest)]
    public async Task Medal_quotes_use_the_medal_recipe_even_when_the_material_is_a_ticket(
        EquipmentUpgradeKind kind, bool protection, EquipmentReinforcementRejection expected)
    {
        var rules = Rules(new(80, 82, 2, "flag", null));
        var medal = Piece() with { Type = ItemTraits.GuildMedal };
        var quote = await rules.QuoteReinforcementAsync(medal, default, kind, 7275, protection);
        Assert.Equal(expected == EquipmentReinforcementRejection.None,
            EquipmentUpgradeRuleService.AcceptsReinforcementSlot(BusinessInventorySpace.GuildMedal, kind, protection));
        Assert.Equal(expected, quote.Rejection);
        Assert.False(quote.IsTicket);
        if (expected == EquipmentReinforcementRejection.None)
        {
            var rule = Assert.IsAssignableFrom<IEquipmentReinforcementRule>(quote.Rule);
            Assert.Equal(3037, rule.MaterialItemId);
            Assert.False(rule.CanUseAutomaticProtection);
            Assert.Null(await rule.ProtectionAsync(7804, default));
        }
    }

    [Theory]
    [InlineData(3037, 4, EquipmentUpgradeKind.Reinforcement, false, false, 100, 4, false)]
    [InlineData(3037, 12, EquipmentUpgradeKind.Reinforcement, false, false, 100, 10, true)]
    [InlineData(3033, 12, EquipmentUpgradeKind.Reinforcement, false, false, 100, 0, false)]
    [InlineData(3037, 12, EquipmentUpgradeKind.Amplification, false, false, 0, 0, false)]
    [InlineData(3037, 12, EquipmentUpgradeKind.Reinforcement, true, false, 0, 0, false)]
    [InlineData(3037, 12, EquipmentUpgradeKind.Reinforcement, false, true, 0, 0, false)]
    public async Task Contribution_only_covers_ordinary_reinforcement_and_clear_cube_costs(
        int recipeMaterial, int offeredCubes, EquipmentUpgradeKind resolvedKind, bool isTicket, bool isPortable,
        int usedGold, int usedCubes, bool fullyFunded)
    {
        var rules = Rules(new(80, 82, 2, "ring", null), recipeMaterial: recipeMaterial);
        var quote = await rules.QuoteReinforcementAsync(Piece(), default);
        var rule = Assert.IsAssignableFrom<IEquipmentReinforcementRule>(quote.Rule);

        var payment = rules.PriceReinforcement(
            quote with { ResolvedKind = resolvedKind, IsTicket = isTicket, IsPortable = isPortable },
            EquipmentUpgradeKind.Reinforcement, new(100, offeredCubes));

        Assert.Equal(new ReinforcementContribution(usedGold, usedCubes), payment.ContributionUsed);
        Assert.Equal(rule.GoldCost - usedGold, payment.CarriedGold);
        Assert.Equal(rule.MaterialCount - usedCubes, payment.CarriedMaterials);
        Assert.Equal(fullyFunded ? new BusinessSlot(BusinessInventorySpace.SharedMaterial, 4) : (BusinessSlot?)null,
            payment.FullyFundedMaterialSlot);
    }

    [Theory]
    [InlineData(false, EquipmentReinforcementRejection.None)]
    [InlineData(true, EquipmentReinforcementRejection.InvalidRequest)]
    public async Task Ordinary_equipment_can_use_a_ticket_without_protection(
        bool protection, EquipmentReinforcementRejection expected)
    {
        var rules = Rules(new(80, 82, 2, "weapon", null));
        var quote = await rules.QuoteReinforcementAsync(Piece(), default, materialItemId: 7275, hasProtection: protection);
        Assert.True(quote.IsTicket);
        Assert.Equal(expected, quote.Rejection);
    }

    [Theory]
    [InlineData(10005169, 10, 0, 1)]
    [InlineData(10005169, 14, 14, 15)]
    [InlineData(10005169, 15, 0, null)]
    [InlineData(10005168, 10, 0, null)]
    public async Task Restricted_random_tool_replaces_only_eligible_equipment(int material, byte current,
        int draw, int? expected)
    {
        var rules = Rules(new(80, 82, 2, "weapon", 45));
        var quote = await rules.QuoteReinforcementAsync(Piece() with { Attribute = current }, default,
            materialItemId: material);
        Assert.True(quote.IsTicket);
        if (expected is null)
        {
            Assert.Equal(EquipmentReinforcementRejection.CannotReinforce, quote.Rejection);
            Assert.Null(quote.Rule);
            return;
        }
        Assert.Equal(EquipmentReinforcementRejection.None, quote.Rejection);
        var rule = Assert.IsAssignableFrom<IEquipmentReinforcementRule>(quote.Rule);
        Assert.Equal((material, 1, 0, false), (rule.MaterialItemId, rule.MaterialCount, rule.GoldCost, rule.CanDestroy));
        Assert.Equal(expected, (int?)rule.ResolveRoll(draw).FixedTargetLevel);
    }

    [Theory]
    [InlineData(19, 5, EquipmentReinforcementOutcome.Downgraded)]
    [InlineData(20, 6, EquipmentReinforcementOutcome.Retained)]
    [InlineData(49, 6, EquipmentReinforcementOutcome.Retained)]
    [InlineData(50, 7, EquipmentReinforcementOutcome.Succeeded)]
    public async Task Lucky_ticket_resolves_each_weighted_outcome(int draw, byte level, EquipmentReinforcementOutcome outcome)
    {
        var rules = Rules(new(80, 82, 2, "weapon", 45));
        var quote = await rules.QuoteReinforcementAsync(Piece() with { Attribute = 6 }, default,
            EquipmentUpgradeKind.LuckyDeed, 10007406);
        var rule = Assert.IsAssignableFrom<IEquipmentReinforcementRule>(quote.Rule).ResolveRoll(draw);
        Assert.Equal(level, rule.FixedTargetLevel);
        Assert.Equal(outcome, rule.AppliedTicketOutcome);
    }

    [Theory]
    [InlineData(5999, true, 2)]
    [InlineData(6000, false, 1)]
    public async Task Lucky_forging_failure_keeps_the_stage(int draw, bool succeeds, byte stage)
    {
        var rules = Rules(new(80, 82, 2, "weapon", 45));
        var decision = await rules.DecideForgingAsync(3000, 45, 1, 10007408, _ => draw, default,
            EquipmentForgingMode.LuckyTicket);
        Assert.Equal(EquipmentForgingRejection.None, decision.Rejection);
        Assert.Equal(succeeds, decision.Succeeded);
        Assert.Equal(stage, decision.NewLevel);
        Assert.Equal(1, decision.MaterialCount);
    }

    [Theory]
    [InlineData(10005166, EquipmentForgingRejection.None, 2, 1)]
    [InlineData(10005167, EquipmentForgingRejection.InvalidRequest, 0, 0)]
    public async Task Fixed_forging_ticket_checks_the_equipment_template(int ticketId,
        EquipmentForgingRejection reason, byte stage, int cost)
    {
        var rules = Rules(new(80, 82, 2, "weapon", 45));
        var decision = await rules.DecideForgingAsync(3000, 45, 0, ticketId, _ => 0, default);
        Assert.Equal((reason, stage, cost), (decision.Rejection, decision.NewLevel, decision.MaterialCount));
    }

    [Theory]
    [InlineData("amulet", 7)]
    [InlineData("wrist", 8)]
    [InlineData("ring", 9)]
    public async Task Jewelry_without_durability_supports_rules_and_maps_cost_by_type(string type, int weight)
    {
        var rules = Rules(new(80, 82, 2, type, null));
        var core = Piece() with { Durability = 123 };
        var quote = await rules.QuoteReinforcementAsync(core, default);
        Assert.Equal(EquipmentReinforcementRejection.None, quote.Rejection);
        Assert.Equal(100 * weight, Assert.IsAssignableFrom<IEquipmentReinforcementRule>(quote.Rule).GoldCost);
        var invest = await rules.DecideOutworldAsync(EquipmentOutworldAction.Invest,
            3000, 0, 0, 1286, 3, 0, default);
        Assert.Equal(EquipmentOutworldRejection.None, invest.Rejection);
        Assert.Equal((byte)3, invest.AmplifyType);
        Assert.Equal(EquipmentAmplificationRejection.None,
            (await rules.CheckAmplificationAsync(core with { AmplifyType = 3 }, default)).Rejection);
        Assert.Equal(EquipmentForgingRejection.NotWeapon,
            (await rules.DecideForgingAsync(3000, 123, 0, 3326, _ => 0, default)).Rejection);
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(0, 1, false)]
    [InlineData(45, 44, false)]
    [InlineData(45, 45, true)]
    public async Task Declared_durability_requires_exact_full_value(ushort maximum, ushort current, bool allowed)
    {
        var rules = Rules(new(80, 82, 2, "weapon", maximum));
        var core = Piece() with { Durability = current };
        Assert.Equal(allowed ? EquipmentReinforcementRejection.None : EquipmentReinforcementRejection.Durability,
            (await rules.QuoteReinforcementAsync(core, default)).Rejection);
        Assert.Equal(allowed ? EquipmentForgingRejection.None : EquipmentForgingRejection.Durability,
            (await rules.DecideForgingAsync(3000, current, 0, 3326, _ => 0, default)).Rejection);
        Assert.Equal(allowed ? EquipmentAmplificationRejection.None : EquipmentAmplificationRejection.Durability,
            (await rules.CheckAmplificationAsync(core with { AmplifyType = 3 }, default)).Rejection);
    }

    [Fact]
    public async Task Original_upgrade_prohibition_is_interpreted_by_rules()
    {
        var definition = new EquipmentDefinition(80, 82, 2, "weapon", 45)
            { ImpossibleContents = new HashSet<string> { "upgrade" } };
        var rules = Rules(definition);
        Assert.Equal(EquipmentReinforcementRejection.UnsupportedContent,
            (await rules.QuoteReinforcementAsync(Piece(), default)).Rejection);
        Assert.Equal(EquipmentAmplificationRejection.Forbidden,
            (await rules.CheckAmplificationAsync(Piece() with { AmplifyType = 3 }, default)).Rejection);
    }

    [Theory]
    [InlineData("title name")]
    [InlineData("unimplemented equipment type")]
    public async Task Valid_but_unsupported_type_is_a_business_rejection(string type)
    {
        var rules = Rules(new(80, 82, 2, type, null));
        Assert.Equal(EquipmentReinforcementRejection.UnsupportedContent,
            (await rules.QuoteReinforcementAsync(Piece(), default)).Rejection);
        Assert.Equal(EquipmentOutworldRejection.UnsupportedContent,
            (await rules.DecideOutworldAsync(EquipmentOutworldAction.Invest, 3000, 0, 0, 1286, 3, 0, default)).Rejection);
    }

    [Theory]
    [InlineData(0, EquipmentAmplificationRejection.NoOption)]
    [InlineData(128, EquipmentAmplificationRejection.UnidentifiedOption)]
    [InlineData(1, EquipmentAmplificationRejection.None)]
    [InlineData(4, EquipmentAmplificationRejection.None)]
    public async Task Amplification_query_distinguishes_attribute_states(byte type, EquipmentAmplificationRejection reason)
    {
        Assert.Equal(reason, (await Rules(new(80, 82, 2, "wrist", null))
            .CheckAmplificationAsync(Piece() with { AmplifyType = type }, default)).Rejection);
    }

    private static ItemSnapshot Piece() => ItemSnapshot.FromCore(StackableItemCore.Create(1, 3000, 1000)
        with { Durability = 45, AmplifyValue = 5 }, false);

    private static EquipmentUpgradeRuleService Rules(EquipmentDefinition definition, int failureWeight = 0, int recipeMaterial = 3037)
    {
        var content = new Content(definition, failureWeight, recipeMaterial);
        return new(content, content, content, content, NullLogger<EquipmentUpgradeRuleService>.Instance);
    }

    private sealed class Content(EquipmentDefinition definition, int failureWeight, int recipeMaterial) : IEquipmentDefinitionSource,
        IEquipmentReinforcementDefinitionSource, IEquipmentOutworldContentSource, IEquipmentForgingContentSource
    {
        public ValueTask<int> InitializeAsync(CancellationToken ct) => ValueTask.FromResult(1);
        public ValueTask<EquipmentDefinition?> GetEquipmentAsync(int id, CancellationToken ct) =>
            ValueTask.FromResult<EquipmentDefinition?>(id == 3000 ? definition : null);
        public ValueTask<EquipmentReinforcementProtectionDefinition?> GetProtectionAsync(int id, CancellationToken ct, EquipmentUpgradeKind kind = EquipmentUpgradeKind.Reinforcement) =>
            ValueTask.FromResult<EquipmentReinforcementProtectionDefinition?>(null);
        public ValueTask<EquipmentReinforcementTable?> GetAmplificationTableAsync(CancellationToken ct) =>
            ValueTask.FromResult<EquipmentReinforcementTable?>(null);

        public ValueTask<EquipmentUpgradeTicketDefinition?> GetTicketAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<EquipmentUpgradeTicketDefinition?>(itemId switch
            {
                7275 => new(EquipmentUpgradeKind.Reinforcement, 5, 100, "fixed", -1),
                10005168 or 10005169 => new(EquipmentUpgradeKind.Reinforcement, 0, 100, "random", -1)
                {
                    AllowedRarities = [2],
                    AllowedTargetItemIds = new HashSet<int> { itemId == 10005169 ? 3000 : 3001 },
                    AllowedEquipmentLevels = (1, 85),
                    AllowedCurrentUpgradeLevels = (0, 14),
                    RandomLevels = Enumerable.Range(1, 15).Select(level => new EquipmentUpgradeTicketLevel((byte)level, 1)).ToArray(),
                    SlotRestriction = 1,
                },
                _ => null,
            });

        public ValueTask<EquipmentForgingConsumable?> GetConsumableAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<EquipmentForgingConsumable?>(itemId switch
            {
                10005166 => new EquipmentForgingConsumable.FixedTicket(2, 100, new HashSet<int> { 3000 }),
                10005167 => new EquipmentForgingConsumable.FixedTicket(2, 100, new HashSet<int> { 3001 }),
                _ => null,
            });

        public ValueTask<EquipmentLuckyUpgradeTicket?> GetLuckyTicketAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<EquipmentLuckyUpgradeTicket?>(itemId switch
            {
                10007406 => new(EquipmentLuckyUpgradeKind.Reinforcement, [2],
                    new Dictionary<byte, EquipmentLuckyUpgradeWeights> { [6] = new(20, 30, 50) }),
                10007408 => new(EquipmentLuckyUpgradeKind.Forging, [2],
                    new Dictionary<byte, EquipmentLuckyUpgradeWeights> { [1] = new(0, 40, 60) }),
                _ => null,
            });

        public async ValueTask<EquipmentReinforcementTable?> GetGuildMedalTableAsync(CancellationToken ct) =>
            (await GetNormalTableAsync(ct))! with { MedalMaterialWeights = [1, 1, 1] };

        public ValueTask<EquipmentReinforcementTable?> GetNormalTableAsync(CancellationToken ct) =>
            ValueTask.FromResult<EquipmentReinforcementTable?>(new([new(1, new double[19], failureWeight, 1, 0, recipeMaterial, 10)],
                Enumerable.Repeat(100, 100).ToArray(), [1, 1, 1], Enumerable.Range(0, 12).Select(x => (double)x).ToArray(),
                new Dictionary<int, double> { [0] = 1 }, new Dictionary<int, int>(), new Dictionary<int, int>(),
                new(3243, 40, 10, new Dictionary<int, double>(), new Dictionary<int, int>()), 12));
        ValueTask<EquipmentOutworldTable?> IEquipmentOutworldContentSource.GetAsync(CancellationToken ct) =>
            ValueTask.FromResult<EquipmentOutworldTable?>(new(55, new Dictionary<int, int>(),
                new Dictionary<int, int>(), new Dictionary<int, EquipmentOutworldMaterialDefinition> { [1286] = new(0, 1) },
                new Dictionary<int, EquipmentOutworldMaterialDefinition>(),
                new Dictionary<int, IReadOnlyDictionary<byte, ushort>> { [2] = new Dictionary<byte, ushort> { [3] = 5 } }, []));
        ValueTask<EquipmentForgingTable?> IEquipmentForgingContentSource.GetAsync(CancellationToken ct) =>
            ValueTask.FromResult<EquipmentForgingTable?>(new(2, [new(1, 10000, 1), new(2, 5000, 1.11)],
                new Dictionary<int, EquipmentForgingMaterial> { [82] = new(3326, 39) }, [1, 1, 1]));
    }
}
