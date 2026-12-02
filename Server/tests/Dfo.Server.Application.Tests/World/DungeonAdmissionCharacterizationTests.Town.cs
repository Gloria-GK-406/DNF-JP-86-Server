using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.ExpertJobs;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.ExpertJobs;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

/// <summary>
/// Town-side points of the dungeon family (P19, P20, P22, P23, P26): each refusal is shown against a control on the
/// same input without the occupancy, so the occupancy is what changes the answer.
/// </summary>
public sealed partial class DungeonAdmissionCharacterizationTests
{
    // ---- P19 ExpertJobDomainService.GiveUpAsync ------------------------------------------------------------------

    [Fact]
    public async Task P19_a_participation_refuses_giving_up_the_expert_job_as_invalid_state()
    {
        using var f = ExpertFixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var job = f.Services.GetRequiredService<IExpertJobDomainService>().Get(f.Session.CharacterId);
            // Without occupancy the give-up reaches its price, which the fixture's gold cannot pay.
            Assert.Equal(ExpertJobGiveUpRejection.InsufficientGold, (await GiveUp(f, job)).Rejection);
            await Claim(f, DungeonParticipationMode.Ordinary);

            Assert.Equal(ExpertJobGiveUpRejection.InvalidState, (await GiveUp(f, job)).Rejection);
        });
    }

    // ---- P20 ExpertJobProductionOperations (craft) ---------------------------------------------------------------

    [Fact]
    public async Task P20_a_participation_refuses_crafting_as_invalid_state()
    {
        using var f = ExpertFixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            Assert.Equal(ExpertJobProductionRejection.InvalidRecipe, await Craft(f));
            await Claim(f, DungeonParticipationMode.Ordinary);

            Assert.Equal(ExpertJobProductionRejection.InvalidState, await Craft(f));
        });
    }

    [Fact]
    public async Task P20_an_open_expert_store_refuses_crafting_as_invalid_state()
    {
        using var f = ExpertFixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            Assert.NotNull(f.Services.GetRequiredService<IExpertStoreDomainService>().TryOpen(f.Session, Area, Placement));

            Assert.Equal(ExpertJobProductionRejection.InvalidState, await Craft(f));
        });
    }

    /// <summary>
    /// P20, A3: the expert store is asked by character, so a store recorded under another session of the same
    /// character refuses as well. <see cref="IExpertStoreDomainService.TryOpen"/> does not check the session, which
    /// is how a store held by a session other than the acting one is set up here.
    /// </summary>
    [Fact]
    public async Task P20_an_expert_store_held_under_another_session_of_the_character_still_refuses_crafting()
    {
        using var f = ExpertFixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var other = f.Session with { ConnectionGeneration = f.Session.ConnectionGeneration + 1 };
            var stores = f.Services.GetRequiredService<IExpertStoreDomainService>();
            Assert.NotNull(stores.TryOpen(other, Area, Placement));
            Assert.False(stores.HasOpenStore(f.Session));

            Assert.Equal(ExpertJobProductionRejection.InvalidState, await Craft(f));
        });
    }

    // ---- P22 the points that ask only the participation ----------------------------------------------------------
    // Already pinned elsewhere: equipment emancipation (EquipmentEmancipateDomainTests.
    // Dungeon_occupancy_refuses_conversion_without_spending_and_departure_allows_it, NotInTown, every mode) and the lucky
    // character burning toggle (LuckyCharacterEventTests.Burning_cannot_change_while_a_character_occupies_a_dungeon,
    // OutsideTown). Item use place and cargo moves also have tower-seat cases (CharacterItemUseTests.
    // A_tower_member_uses_the_existing_dungeon_item_rules, WarehouseStorageTests.Tower_members_cannot_move_sort_or_change_cargo_but_can_sort_carried_items).

    [Fact]
    public async Task P22_avatar_treatment_is_refused_as_invalid_request_under_a_participation()
    {
        using var f = new ShopFixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var treatment = f.Services.GetRequiredService<IAvatarTreatmentDomainService>();
            var input = new AvatarTreatmentInput(new(BusinessInventorySpace.Consumable, 0), new(BusinessInventorySpace.Avatar, 0), null);
            async Task<AvatarTreatmentRejection> Apply()
            {
                await using var tx = Scope(f).Begin();
                return (await TestEffectFootprints.Run(f.Session, footprint => treatment.ApplyAsync(f.Session, input, footprint, default))).Rejection;
            }
            Assert.Equal(AvatarTreatmentRejection.ItemUnavailable, await Apply());
            await Claim(f, DungeonParticipationMode.Ordinary);

            Assert.Equal(AvatarTreatmentRejection.InvalidRequest, await Apply());
        });
    }

    [Fact]
    public async Task P22_avatar_conversion_is_refused_as_no_session_under_a_participation()
    {
        using var f = new ShopFixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var conversion = f.Services.GetRequiredService<IAvatarConversionDomainService>();
            var input = new AvatarConversionInput(1, [new(new(BusinessInventorySpace.Avatar, 0), 1)], 0);
            async Task<AvatarConversionRejection> Convert()
            {
                await using var tx = Scope(f).Begin();
                return (await TestEffectFootprints.Run(f.Session, footprint => conversion.ConvertAsync(f.Session, input, footprint, default))).Rejection;
            }
            Assert.Equal(AvatarConversionRejection.InvalidMaterial, await Convert());
            await Claim(f, DungeonParticipationMode.Ordinary);

            Assert.Equal(AvatarConversionRejection.NoSession, await Convert());
        });
    }

    [Fact]
    public async Task P22_inventory_expansion_is_refused_as_no_session_under_a_participation()
    {
        using var f = new ShopFixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var expansion = f.Services.GetRequiredService<IInventoryExpansionDomainService>();
            async Task<InventoryExpansionRejection> Use()
            {
                await using var tx = Scope(f).Begin();
                return (await expansion.UseItemAsync(f.Session, new(BusinessInventorySpace.AccountCargo, 0),
                    InventoryExpansionKind.Main, f.Clock.GetUtcNow(), default)).Rejection;
            }
            Assert.Equal(InventoryExpansionRejection.InvalidRequest, await Use());
            await Claim(f, DungeonParticipationMode.Ordinary);

            Assert.Equal(InventoryExpansionRejection.NoSession, await Use());
        });
    }

    [Fact]
    public async Task P22_a_cargo_move_is_refused_as_item_cannot_occupy_slot_under_a_participation()
    {
        using var f = new ShopFixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var cargo = f.Services.GetRequiredService<ICargoTransferDomainService>();
            async Task<ItemMoveOutcome> Move()
            {
                await using var tx = Scope(f).Begin();
                return await cargo.MoveAsync(f.Session, new(BusinessInventorySpace.Consumable, 0), new(BusinessInventorySpace.Consumable, 1), 1, default);
            }
            Assert.Equal(ItemMoveRefusal.BothSlotsEmpty, Assert.IsType<ItemMoveOutcome.Refused>(await Move()).Reason);
            await Claim(f, DungeonParticipationMode.Ordinary);

            Assert.Equal(ItemMoveRefusal.ItemCannotOccupySlot, Assert.IsType<ItemMoveOutcome.Refused>(await Move()).Reason);
        });
    }

    [Fact]
    public async Task P22_item_use_place_is_the_dungeon_under_a_participation()
    {
        using var f = new ShopFixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var itemUse = f.Services.GetRequiredService<ICharacterItemUseDomainService>();
            Assert.Equal(ItemUsePlace.Village, await itemUse.PlaceAsync(f.Session.CharacterId, default));
            await Claim(f, DungeonParticipationMode.Ordinary);

            Assert.Equal(ItemUsePlace.Dungeon, await itemUse.PlaceAsync(f.Session.CharacterId, default));
        });
    }

    // ---- P23 NpcShopDomainService.PurchaseAsync ------------------------------------------------------------------
    // The boss tower branch (CanShop) is pinned by BossTowerDomainServiceTests.Npc_exchange_requires_the_current_maps_real_npc_and_cannot_open_other_shops.

    [Fact]
    public async Task P23_a_participation_outside_the_boss_tower_makes_the_shop_unavailable()
    {
        using var f = new ShopFixture();
        await f.Seed(121, 1000, 100, 3);
        var owner = await TestGameplay.RunAsync(f.Services, () => Claim(f.Services, f.Session.CharacterId, DungeonParticipationMode.Ordinary));

        Assert.Equal(NpcShopRejection.ShopUnavailable, (await f.DomainPurchase(2000, 1, f.Session)).Rejection);
        Assert.Equal(0, f.Count(2000));

        await TestGameplay.RunAsync(f.Services, async () =>
        {
            await using var tx = Scope(f).Begin();
            f.Services.GetRequiredService<IDungeonParticipationDomainService>().Release(f.Session.CharacterId, owner);
            await tx.CommitAsync(default);
        });
        Assert.Equal(NpcShopRejection.None, (await f.DomainPurchase(2000, 1, f.Session)).Rejection);
    }

    // ---- P26 TeleportConsumableDomainService.UseAsync ------------------------------------------------------------
    // The protocol path is covered by TeleportConsumableTests.Destination_level_requirement_and_dungeon_state_refuse_without_consuming,
    // which does not name the refusal.

    /// <summary>P26, A5: only the run is asked; a participation without a run is not refused here.</summary>
    [Fact]
    public async Task P26_an_ordinary_run_refuses_a_teleport_as_character_state_unavailable_and_a_participation_alone_does_not()
    {
        using var f = TeleportConsumableTests.Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var teleports = f.Services.GetRequiredService<ITeleportConsumableDomainService>();
            async Task<ItemUsability> Use()
            {
                await using var tx = Scope(f).Begin();
                return (await TestEffectFootprints.Run(f.Session, footprint => teleports.UseAsync(f.Session,
                    new(BusinessInventorySpace.Consumable, 0), 2000, 11, new ChannelEntryIdentity(1, 10011, ChannelEntryKind.General),
                    footprint, default))).Status;
            }
            // The slot is empty, so a teleport that gets past the character state stops at the item.
            Assert.Equal(ItemUsability.NotAUsableItem, await Use());
            await Claim(f, DungeonParticipationMode.Ordinary);
            Assert.Equal(ItemUsability.NotAUsableItem, await Use());
            await BeginRun(f);

            Assert.Equal(ItemUsability.CharacterStateUnavailable, await Use());
        });
    }

    // ---- helpers ---------------------------------------------------------------------------------------------------

    private static readonly TownAreaKey Area = new(1, 0, 0);
    private static readonly ExpertStorePlacement Placement = new(ExpertStoreKind.DisjointMachine, [], 0, 100, 200, 0);

    /// <summary>An alchemist whose connected quest is cleared and whose give-up costs more gold than the fixture carries.</summary>
    private static ShopFixture ExpertFixture()
    {
        var f = new ShopFixture(s => s.AddSingleton<IExpertJobDefinitionSource>(new ExpertJobs()));
        f.Sql($"""
            INSERT INTO character_expert_job(character_id,expert_job_type) VALUES(1,{(byte)ExpertJobType.Alchemist});
            INSERT INTO character_invisible_flags(character_id,slot_index,flag_value) VALUES(1,{ExpertJobs.Quest},1);
            """);
        return f;
    }

    private static async Task<ExpertJobGiveUpResult> GiveUp(ShopFixture f, ICharacterExpertJob job)
    {
        await using var tx = Scope(f).Begin();
        return await TestEffectFootprints.Run(f.Session, footprint => job.GiveUpAsync(f.Session, footprint, default));
    }

    private static async Task<ExpertJobProductionRejection> Craft(ShopFixture f)
    {
        var alchemist = await f.Services.GetRequiredService<IExpertJobDomainService>().Get(f.Session.CharacterId).GetAlchemistAsync(default);
        Assert.NotNull(alchemist);
        await using var tx = Scope(f).Begin();
        return (await TestEffectFootprints.Run(f.Session, footprint => alchemist.CraftAsync(f.Session, 1, 1, footprint, default))).Rejection;
    }

    private sealed class ExpertJobs : IExpertJobDefinitionSource
    {
        public const int Quest = 9101;
        private readonly ExpertJobDefinition alchemist = new(ExpertJobType.Alchemist, [5, 20], [1_000_000], new HashSet<int> { Quest },
            new HashSet<int>(), new Dictionary<int, byte>(), 0, 0, new Dictionary<int, int>(), new Dictionary<byte, int>())
        {
            Production = new(new Dictionary<int, ExpertJobRecipeDefinition>(), [new(0, 100, new(3, 3))],
                new Dictionary<int, ExpertJobExtractorDefinition>(), new Dictionary<(int, int, int), ExpertJobExtractionRule>(), [], [], null),
        };
        public ValueTask<ExpertJobDefinition?> FindAsync(ExpertJobType requested, CancellationToken ct) =>
            ValueTask.FromResult<ExpertJobDefinition?>(requested == ExpertJobType.Alchemist ? alchemist : null);
        public ValueTask<ExpertJobType?> FindDrawingJobAsync(int itemId, CancellationToken ct) => ValueTask.FromResult<ExpertJobType?>(null);
    }
}
