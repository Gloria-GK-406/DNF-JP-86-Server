using System.Buffers.Binary;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Content;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game.CeraShopPurchase;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

/// <summary>Real-archive purchases of the product categories the catalog audit found refused:
/// packages carrying account contracts, items with a usable period, packages carrying a coin
/// whose daily limit belongs to NPC shops, and the skill build expansion ticket.</summary>
public sealed class CeraShopRejectedCategoryTests
{
    [SkippableTheory]
    [InlineData(295516, 3)]
    [InlineData(455192, 4)]
    public async Task Inline_avatar_grants_complete_stat_only(int product, byte dangling)
    {
        SkipWithoutArchive();
        using var shop = Rich();
        var entry = await CartEntryAsync(shop, product);
        Assert.Equal(CeraShopRejection.InvalidChoice, (await shop.Buy(entry with { Attribute = dangling })).Rejection);
        Assert.Equal(Funds, shop.Cera);
        var result = await shop.Buy(entry with { Attribute = (byte)(dangling - 1) });
        Assert.True(result.Receipt is not null, result.Detail);
        Assert.Equal(Funds - await PriceAsync(shop, product), shop.Cera);
    }

    [SkippableTheory]
    [InlineData(101078, 16)]
    [InlineData(102494, 80)]
    public async Task Initial_flag_two_preserves_account_cooldown(int product, int restriction)
    {
        SkipWithoutArchive();
        using var shop = Rich();
        shop.Host.Sql("UPDATE character_stats SET carried_gold=300000 WHERE character_id=1");
        var entry = await CartEntryAsync(shop, product);
        var result = await shop.Buy(entry);
        Assert.True(result.Receipt is not null, result.Detail);
        Assert.Equal(shop.Host.Clock.GetUtcNow().AddDays(1).ToUnixTimeSeconds(),
            shop.Host.Scalar($"SELECT end_time FROM account_purchase_restrictions WHERE account_id=1 AND restriction_id={restriction}"));
        Assert.Equal(CeraShopRejection.PurchaseRestricted, (await shop.Buy(entry)).Rejection);
    }

    [SkippableFact]
    public async Task Slot_ticket_increases_roster_capacity_atomically_up_to_forty()
    {
        SkipWithoutArchive();
        using var shop = Rich();
        var roster = shop.Host.Services.GetRequiredService<ICharacterRosterDomainService>();
        var ticket = await CartEntryAsync(shop, 103660);
        Assert.Equal(32, (await roster.GetAccountRosterAsync(new(1), default)).SlotLimit);
        Assert.NotNull((await shop.Buy(ticket)).Receipt);
        Assert.Equal(33, (await roster.GetAccountRosterWithAppearanceAsync(new(1), default)).SlotLimit);
        Assert.Equal(0, shop.Host.Count(2660239));
        shop.Host.Sql("UPDATE accounts SET extra_character_slots=7 WHERE account_id=1");
        Assert.Equal(CeraShopRejection.PurchaseRestricted, (await shop.Buy(ticket, ticket)).Rejection);
        Assert.NotNull((await shop.Buy(ticket)).Receipt);
        Assert.Equal(40, (await roster.GetAccountRosterAsync(new(1), default)).SlotLimit);
        Assert.Equal(CeraShopRejection.PurchaseRestricted, (await shop.Buy(ticket)).Rejection);
        Assert.Equal(Funds - 5800, shop.Cera);
    }

    [SkippableFact]
    public async Task Slot_ticket_refuses_gifts_and_rolls_back_charges_on_storage_failure()
    {
        SkipWithoutArchive();
        using var shop = Rich();
        var ticket = await CartEntryAsync(shop, 103660);
        var rules = shop.Host.Services.GetRequiredService<ICeraShopRuleService>();
        Assert.Equal(CeraShopRejection.UnsupportedProduct, (await rules.QuoteAsync(
            new(0, 1, 0, [ticket]) { GiftRecipientName = "gift3"u8.ToArray() }, 85, shop.Host.Clock.GetUtcNow(), default)).Rejection);
        shop.Host.Sql("CREATE TRIGGER fail_slots BEFORE UPDATE OF extra_character_slots ON accounts BEGIN SELECT RAISE(ABORT,'forced'); END;");
        await Assert.ThrowsAsync<SqliteException>(() => shop.Buy(ticket));
        Assert.Equal(Funds, shop.Cera);
        Assert.Equal(0, shop.Host.Scalar("SELECT extra_character_slots FROM accounts WHERE account_id=1"));
    }

    private const int SkillTicket = 100494;

    public static TheoryData<int, int[]> ContractPackages => new()
    {
        // product, then (premium type, days) pairs per contract component.
        { 3584, [22, 7, 27, 7] },
        { 4675, [27, 3, 22, 3] },
        { 3961, [27, 7] },
        { 4551, [84, 7] },
        { 4571, [84, 15] },
        { 4491, [97, 15] },
    };

    [SkippableTheory]
    [MemberData(nameof(ContractPackages))]
    public async Task Contract_package_renews_each_contract_and_delivers_the_rest(int product, int[] terms)
    {
        SkipWithoutArchive();
        using var shop = Rich();
        var now = shop.Host.Clock.GetUtcNow().ToUnixTimeSeconds();
        var contracts = Pairs(terms);
        // Expired contracts restart from now, as an ordinary contract purchase does.
        foreach (var (type, _) in contracts)
            shop.Host.Sql($"INSERT INTO account_premiums(account_id,premium_type,end_time) VALUES(1,{type},1)");
        var price = await PriceAsync(shop, product);
        var entry = await CartEntryAsync(shop, product);

        var first = await shop.Buy(entry);
        Assert.True(first.Receipt is not null, $"{first.Rejection}: {first.Detail}");
        Assert.Equal(Funds - price, shop.Cera);
        foreach (var (type, days) in contracts)
            Assert.Equal(now + days * 86400L, shop.Host.Scalar($"SELECT end_time FROM account_premiums WHERE premium_type={type}"));
        Assert.Equal(contracts.Select(c => c.Type).Order(), first.Receipt.GrantedPremiums.Select(p => p.PremiumType).Order());
        foreach (var item in new[] { 31, 33, 44, 45, 2660410, 2660411, 10000390 })
            Assert.Equal(0, shop.Host.Count(item));
        Assert.NotEmpty(first.Receipt.Updates);

        var renewal = await shop.Buy(entry);
        Assert.True(renewal.Receipt is not null, $"{renewal.Rejection}: {renewal.Detail}");
        foreach (var (type, days) in contracts)
            Assert.Equal(now + days * 2 * 86400L, shop.Host.Scalar($"SELECT end_time FROM account_premiums WHERE premium_type={type}"));
        Assert.Equal(Funds - price * 2, shop.Cera);
    }

    [SkippableFact]
    public async Task Contract_package_notifies_each_contract_like_a_direct_purchase()
    {
        SkipWithoutArchive();
        using var shop = Rich();
        await shop.Handle(new CeraShopPurchaseInput(0, 0, 0, [await CartEntryAsync(shop, 3584)]));
        Assert.Equal(3584, Assert.Single(shop.Host.Sender.Messages.OfType<CeraShopPurchaseResponse>()).ProductId);
        var granted = shop.Host.Sender.Messages.Where(m => m.GetType().Name == "PremiumGrantedMessage")
            .Select(shop.Encode).ToArray();
        Assert.Equal([22, 27], granted.Select(frame => (int)frame[17]).Order());
        Assert.All(granted, frame => Assert.Equal(7 * 86400L, BinaryPrimitives.ReadInt64LittleEndian(frame.AsSpan(18, 8))));
    }

    [SkippableFact]
    public async Task Contract_package_cannot_be_a_gift_and_leaves_no_trace()
    {
        SkipWithoutArchive();
        using var shop = Rich();
        var entry = await CartEntryAsync(shop, 4551);
        var rules = shop.Host.Services.GetRequiredService<ICeraShopRuleService>();
        var now = shop.Host.Clock.GetUtcNow();
        Assert.Equal(CeraShopRejection.None, (await rules.QuoteAsync(new(0, 0, 0, [entry]), 85, now, default)).Rejection);
        Assert.Equal(CeraShopRejection.UnsupportedProduct, (await rules.QuoteAsync(
            new(0, 1, 0, [entry]) { GiftRecipientName = "gift3"u8.ToArray() }, 85, now, default)).Rejection);

        SeedGiftRecipient(shop);
        await CeraPurchaseWire.SendAsync(shop.Host, GiftCart("gift3", entry));
        Assert.Null(Assert.Single(shop.Host.Sender.Messages.OfType<CeraShopPurchaseResponse>()).ProductId);
        Assert.Equal(Funds, shop.Cera);
        Assert.Equal(0, shop.Host.Scalar("SELECT COUNT(*) FROM account_premiums"));
        Assert.Equal(0, shop.Host.Scalar("SELECT COUNT(*) FROM items"));
        Assert.Empty(await TestUseCase.Mailbox(shop.Host.Services).InboxAsync(new(3)));
    }

    [SkippableFact]
    public async Task Contract_package_failures_leave_payment_items_and_contracts_unchanged()
    {
        SkipWithoutArchive();
        using var shop = Rich();
        var entry = await CartEntryAsync(shop, 3584);
        shop.Host.Sql("UPDATE accounts SET cera=28799");
        Assert.Equal(CeraShopRejection.InsufficientFunds, (await shop.Buy(entry)).Rejection);
        Assert.Equal(28799, shop.Cera);
        shop.Host.Sql($"UPDATE accounts SET cera={Funds}");
        shop.Host.Sql("CREATE TRIGGER fail_expert BEFORE INSERT ON account_premiums WHEN NEW.premium_type=27 BEGIN SELECT RAISE(ABORT,'forced'); END;");
        await Assert.ThrowsAsync<SqliteException>(() => shop.Buy(entry));
        Assert.Equal(Funds, shop.Cera);
        Assert.Equal(0, shop.Host.Scalar("SELECT COUNT(*) FROM account_premiums"));
        Assert.Equal(0, shop.Host.Scalar("SELECT COUNT(*) FROM items"));
    }

    [SkippableTheory]
    [InlineData(102935, 7829, 3)]
    [InlineData(103279, 10008017, 30)]
    [InlineData(5160, 109, 7)]
    public async Task Usable_period_stackable_expires_its_declared_days_after_purchase(int product, int item, int days)
    {
        SkipWithoutArchive();
        using var shop = Rich();
        var result = await shop.Buy(await CartEntryAsync(shop, product));
        Assert.True(result.Receipt is not null, $"{result.Rejection}: {result.Detail}");
        var delivered = result.Receipt.Updates.SelectMany(update => update.Items).Where(i => i.Core.ItemId == item).ToArray();
        Assert.NotEmpty(delivered);
        Assert.All(delivered, i => Assert.Equal(shop.Host.Clock.GetUtcNow().AddDays(days).ToUnixTimeSeconds(), i.Core.ExpireTime));
        Assert.Equal(Funds - await PriceAsync(shop, product), shop.Cera);
    }

    [SkippableFact]
    public async Task Usable_period_avatar_in_a_package_expires_after_thirty_days()
    {
        SkipWithoutArchive();
        using var shop = Rich();
        var result = await shop.Buy(await CartEntryAsync(shop, 4091));
        Assert.True(result.Receipt is not null, $"{result.Rejection}: {result.Detail}");
        var avatar = Assert.Single(result.Receipt.Updates.SelectMany(update => update.Items), i => i.Core.ItemId == 2685259);
        Assert.Equal(shop.Host.Clock.GetUtcNow().AddDays(30).ToUnixTimeSeconds(), avatar.AvatarDetail!.ExpireDate);
        Assert.Equal(Funds - 5880, shop.Cera);
    }

    [SkippableFact]
    public async Task Usable_period_purchase_refuses_short_funds_and_a_full_bag_without_side_effects()
    {
        SkipWithoutArchive();
        using var shop = Rich();
        var entry = await CartEntryAsync(shop, 103279);
        shop.Host.Sql("UPDATE accounts SET cera=99999");
        Assert.Equal(CeraShopRejection.InsufficientFunds, (await shop.Buy(entry)).Rejection);
        Assert.Equal(99999, shop.Cera);
        Assert.Equal(0, shop.Host.Scalar("SELECT COUNT(*) FROM items"));

        shop.Host.Sql($"UPDATE accounts SET cera={Funds}");
        var placement = (await shop.Host.Services.GetRequiredService<IItemPlacementRuleService>().PlacementForAsync(10008017, default))!;
        // The gift box may also land in a quick slot, so both its own band and the quick slots are filled.
        var full = Enumerable.Range(placement.Destination.FirstIndex, placement.Destination.LastIndex - placement.Destination.FirstIndex + 1)
            .Select(slot => new BusinessSlot(placement.Destination.Space, slot))
            .Concat(Enumerable.Range(0, 6).Select(slot => new BusinessSlot(BusinessInventorySpace.QuickSlot, slot))).ToArray();
        foreach (var slot in full)
            await shop.Host.Seed(LegacyInventoryStorageCoordinates.ToStorage(slot).Index, 3, 1);
        var seeded = full.Length;
        Assert.Equal(CeraShopRejection.NoRoom, (await shop.Buy(entry)).Rejection);
        Assert.Equal(Funds, shop.Cera);
        Assert.Equal(0, shop.Host.Count(10008017));
        Assert.Equal(seeded, shop.Host.Count(3));
    }

    [SkippableFact]
    public async Task Revive_coin_package_delivers_its_coins_despite_the_npc_daily_limit()
    {
        SkipWithoutArchive();
        using var shop = Rich();
        var result = await shop.Buy(await CartEntryAsync(shop, 3897));
        Assert.True(result.Receipt is not null, $"{result.Rejection}: {result.Detail}");
        Assert.Equal(10, shop.Host.Count(42));
        Assert.Equal(Funds - 19800, shop.Cera);
    }

    [SkippableFact]
    public async Task Skill_ticket_unlocks_the_second_build_and_refreshes_user_info()
    {
        SkipWithoutArchive();
        using var shop = Rich();
        // The real current view needs every roster character's required profile rows.
        shop.Host.Sql("""
            INSERT INTO character_condition(character_id,pc_room_state) VALUES(1,0),(2,0);
            INSERT INTO character_pvp_record(character_id) VALUES(1),(2);
            INSERT INTO character_pvp_skill_state(character_id) VALUES(1),(2);
            INSERT INTO character_settings(character_id) VALUES(1),(2);
            INSERT INTO character_expert_job(character_id) VALUES(1),(2);
            """);
        shop.Host.Services.GetRequiredService<Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService>().EnsureInWorld(shop.Host.Session);
        Assert.False((await BuildsAsync(shop)).IsUnlocked(new(1)));
        await shop.Handle(CeraShopTestContent.Input(CeraShopTestContent.Entry(SkillTicket)));
        Assert.Equal(SkillTicket, Assert.Single(shop.Host.Sender.Messages.OfType<CeraShopPurchaseResponse>()).ProductId);
        Assert.Equal(Funds - 5800, shop.Cera);
        Assert.True((await BuildsAsync(shop)).IsUnlocked(new(1)));
        Assert.Equal(0, shop.Host.Scalar("SELECT COUNT(*) FROM items"));
        var current = Assert.Single(shop.Host.Sender.Messages.OfType<CurrentUserStateMessage>());
        Assert.Equal(0, current.Public.Extras.SkillTreeIndex);
        Assert.NotEqual(0xFF, StateSynchronizationPayloadCodec.SkillTreeIndexOnTheWire(current.Public.Extras.SkillTreeIndex));
        Assert.Single(shop.Host.Sender.Messages.OfType<ExtendedUserStateMessage>());
    }

    [SkippableFact]
    public async Task Skill_ticket_is_refused_once_unlocked_twice_in_a_cart_as_a_gift_or_without_funds()
    {
        SkipWithoutArchive();
        using var shop = Rich();
        var ticket = CeraShopTestContent.Entry(SkillTicket);
        var rules = shop.Host.Services.GetRequiredService<ICeraShopRuleService>();
        var now = shop.Host.Clock.GetUtcNow();
        Assert.Equal(CeraShopRejection.None, (await rules.QuoteAsync(new(0, 0, 0, [ticket]), 85, now, default)).Rejection);

        Assert.Equal(CeraShopRejection.PurchaseRestricted, (await shop.Buy(ticket, ticket)).Rejection);
        Assert.Equal(CeraShopRejection.UnsupportedProduct, (await rules.QuoteAsync(
            new(0, 1, 0, [ticket]) { GiftRecipientName = "gift3"u8.ToArray() }, 85, now, default)).Rejection);
        shop.Host.Sql("UPDATE accounts SET cera=5799");
        Assert.Equal(CeraShopRejection.InsufficientFunds, (await shop.Buy(ticket)).Rejection);
        Assert.Equal(5799, shop.Cera);
        Assert.False((await BuildsAsync(shop)).IsUnlocked(new(1)));

        shop.Host.Sql($"UPDATE accounts SET cera={Funds}");
        Assert.NotNull((await shop.Buy(ticket)).Receipt);
        Assert.Equal(CeraShopRejection.PurchaseRestricted, (await shop.Buy(ticket)).Rejection);
        Assert.Equal(Funds - 5800, shop.Cera);
        Assert.Equal(0, shop.Host.Scalar("SELECT COUNT(*) FROM items"));
    }

    // Synthetic content: package 490700700 holds stackable 3 and service item 33.
    [Fact]
    public async Task Package_contract_term_is_the_declared_term_times_the_accumulated_count()
    {
        var content = new CeraShopTestContent();
        content.Items[33] = content.Items[33] with { Premium = new(22, TimeSpan.FromDays(7)) };
        content.Items[490700700] = content.Items[490700700] with { Components = [new(3, 1, 0), new(33, 2, 0)] };
        var quote = await Quote(content, 103945);
        Assert.Equal(CeraShopRejection.None, quote.Rejection);
        Assert.Equal(new CeraShopSubscriptionGrant(Dfo.Server.Abstractions.Accounts.PremiumServiceType.OverEquipmentContract, TimeSpan.FromDays(14)),
            Assert.Single(quote.Quote!.Subscriptions));
        Assert.Equal(3, Assert.Single(quote.Quote.Grants).Item.ItemId);
    }

    [Theory]
    [InlineData("package period")]
    [InlineData("product period")]
    [InlineData("unsold type")]
    [InlineData("undeclared")]
    [InlineData("direct")]
    [InlineData("gift")]
    public async Task Package_contract_outside_the_declared_meaning_stays_refused(string variant)
    {
        var content = new CeraShopTestContent();
        content.Items[33] = content.Items[33] with { Premium = new(variant == "unsold type" ? 1 : 22, TimeSpan.FromDays(7)) };
        if (variant == "undeclared") content.Items[33] = content.Items[33] with { Premium = null };
        if (variant == "package period")
            content.Items[490700700] = content.Items[490700700] with { Components = [new(3, 1, 0), new(33, 1, 7)] };
        if (variant == "product period")
            content.Products[103945] = content.Products[103945] with { Price = new(0, 0, 1888, 30, []) };
        var quote = await Quote(content, variant == "direct" ? 900003 : 103945, gift: variant == "gift");
        Assert.Equal(CeraShopRejection.UnsupportedProduct, quote.Rejection);
        Assert.Null(quote.Quote);
    }

    [Fact]
    public async Task Unrecognized_not_stackable_buy_product_is_refused()
    {
        var content = new CeraShopTestContent();
        Assert.Equal(CeraShopRejection.None, (await Quote(content, 110000)).Rejection);
        content.Products[110000] = content.Products[110000] with { NotStackableBuy = true };
        Assert.Equal(CeraShopRejection.UnsupportedProduct, (await Quote(content, 110000)).Rejection);
    }

    private static ValueTask<CeraShopQuoteResult> Quote(CeraShopTestContent content, int product, bool gift = false)
    {
        var rules = new Dfo.Server.Application.Inventory.CeraShopRuleService(content,
            new Dfo.Server.Application.Inventory.ItemPlacementRuleService(content, TestRequired.Absent<IEquipmentSlotDefinitionSource>()),
            new Dfo.Server.Application.Inventory.ItemArrivalRuleService(), new Dfo.Server.Application.Accounts.AccountWalletRuleService(),
            TestRequired.Absent<IInventoryExpansionDefinitionSource>(), TestRequired.NoExpiration,
            TestRequired.Absent<IServiceItemRewardRuleService>((_, _) => ValueTask.FromResult(false)));
        var input = new CeraShopPurchaseInput(0, gift ? (byte)1 : (byte)0, 0, [CeraShopTestContent.Entry(product)])
            { GiftRecipientName = gift ? "gift3"u8.ToArray() : null };
        return rules.QuoteAsync(input, 85, CeraShopTestContent.Now, default);
    }

    private const int Funds = 200000;

    private static void SkipWithoutArchive() =>
        Skip.If(new PvfContentOptions().ResolveArchivePath() is null, "PVF_ARCHIVE_PATH is not available.");

    private static CeraShopFixture Rich()
    {
        var shop = new CeraShopFixture(useArchive: true);
        shop.Host.Sql($"UPDATE accounts SET cera={Funds}");
        return shop;
    }

    private static (int Type, int Days)[] Pairs(int[] terms) =>
        Enumerable.Range(0, terms.Length / 2).Select(i => (terms[i * 2], terms[i * 2 + 1])).ToArray();

    private static async Task<int> PriceAsync(CeraShopFixture shop, int product) =>
        (await shop.Host.Services.GetRequiredService<ICeraShopDefinitionSource>().GetProductAsync(product, default))!.Price!.Cera;

    private static Task<CharacterSkillBuilds> BuildsAsync(CeraShopFixture shop) =>
        TestGameplay.RunAsync(shop.Host.Services, async () =>
        {
            await using var tx = ((DomainTransactionScope)shop.Host.Services.GetRequiredService<IDomainTransactionAccessor>()).Begin();
            var builds = await shop.Host.Services.GetRequiredService<ICharacterSkillStateDomainService>()
                .BuildsAsync(shop.Host.Session.CharacterId, default);
            await tx.CommitAsync(default);
            return builds;
        });

    /// <summary>The same choices the catalog audit makes: first option of every selection group and the
    /// first declared ability of every avatar that offers one.</summary>
    internal static async Task<CeraShopPurchaseEntry> CartEntryAsync(CeraShopFixture shop, int productId)
    {
        var catalog = shop.Host.Services.GetRequiredService<ICeraShopDefinitionSource>();
        var product = (await catalog.GetProductAsync(productId, default))!;
        var root = await catalog.GetItemAsync(product.ItemId, default);
        if (root is not { Kind: CeraShopItemKind.Package }) return new(0, 0, 0, productId, [], []);
        var avatars = new Dictionary<int, byte>();
        var selections = new List<CeraShopSelection>();
        var anyAbility = false;
        async Task Walk(CeraShopItemDefinition item, int depth)
        {
            if (depth > 8) return;
            if (item.Kind == CeraShopItemKind.Avatar)
            {
                var abilities = item.Avatar?.SelectableAbilities ?? [];
                anyAbility |= !abilities.IsEmpty;
                avatars.TryAdd(item.ItemId, abilities.IsEmpty ? (byte)0 : (byte)abilities[0]);
                return;
            }
            if (item.Kind != CeraShopItemKind.Package) return;
            var components = item.Components.ToList();
            for (var group = 0; group < item.SelectionGroups.Length; group++)
            {
                if (selections.Any(s => s.PackageItemId == item.ItemId && s.GroupIndex == group)) continue;
                selections.Add(new(item.ItemId, (ushort)group, 0));
                if (!item.SelectionGroups[group].Choices.IsEmpty) components.Add(item.SelectionGroups[group].Choices[0]);
            }
            foreach (var component in components)
                if (await catalog.GetItemAsync(component.ItemId, default) is { } child) await Walk(child, depth + 1);
        }
        await Walk(root, 0);
        return new(0, 0, 0, productId,
            anyAbility ? avatars.Select(pair => new CeraShopAvatarChoice(pair.Key, pair.Value)).ToImmutableArray() : [],
            selections.ToImmutableArray());
    }

    private static byte[] GiftCart(string recipient, params CeraShopPurchaseEntry[] products)
    {
        var name = System.Text.Encoding.UTF8.GetBytes(recipient);
        var ordinary = CeraPurchaseWire.Body(CeraShopTestContent.Input(products));
        var prefix = new byte[6];
        prefix[1] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(prefix.AsSpan(2), name.Length);
        return [.. prefix, .. name, .. ordinary[2..]];
    }

    private static void SeedGiftRecipient(CeraShopFixture shop) => shop.Host.Sql("""
        INSERT INTO accounts(account_id,m_id,cera) VALUES(2,'gift-recipient',0);
        INSERT INTO characters(character_id,account_id,name,job,level,slot_index) VALUES(3,2,'gift3',12,85,0);
        INSERT INTO character_stats(character_id,carried_gold) VALUES(3,0);
        """);
}
