using Dfo.Server.Testing;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Tests.Characters;

public sealed class CharacterEntryInventoryTests
{
    internal static async ValueTask<SelectCharacterResult> CreateLifecycleResultAsync(
        AccountId accountId, int characterId, ushort slotIndex)
    {
        var selected = Character(characterId, slotIndex);
        return await EntryServices.Create(
                new StubCharacterDomainService(selected),
                new StubInventoryEntryService(EmptyInventory(accountId, selected.Identity.CharacterId)),
                new StubCharacterEntryStateDomainService(EmptyCharacterEntry(selected.Identity.CharacterId)),
                new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)))
            .EnterAsync(accountId, slotIndex, StubChannelEntryPolicy.GeneralChannel, CancellationToken.None);
    }

    [Fact]
    public void EquippedCreatureQuery_UsesTheInventoryOwnedCreatureSlotAndItemKind()
    {
        var characterId = new CharacterId(50);
        var inventory = new CharacterInventoryEntryState(
            characterId,
            [
                new InventoryContainerState(
                    InventoryContainerType.Equipment,
                    0,
                    [new InventoryItemState(new ItemIdentity(1), 25, Core(9001, 1, itemKind: 5))]),
            ],
            [],
            new CharacterItemValueEntryState([], []),
            [],
            new CharacterRentalEntryState([]),
            new InventoryGoldLimitState(0, 0));

        var itemId = new EquippedCreatureQuery().GetItemId(inventory);

        Assert.Equal(9001, itemId);
    }

    [Fact]
    public async Task InventoryEntry_LoadsExplicitOrderedCharacterContainersAndSeparateAccountCargo()
    {
        var accountId = new AccountId(41);
        var characterId = new CharacterId(51);
        var equipment = StorageItem(
            1,
            InventoryOwnerType.Character,
            characterId.Value,
            characterId,
            InventoryContainerType.Equipment,
            8,
            itemId: 108);
        var mainLater = StorageItem(
            2,
            InventoryOwnerType.Character,
            characterId.Value,
            characterId,
            InventoryContainerType.Main,
            9,
            itemId: 109);
        var mainEarlier = StorageItem(
            3,
            InventoryOwnerType.Character,
            characterId.Value,
            characterId,
            InventoryContainerType.Main,
            4,
            itemId: 104);
        var runtime = StorageItem(
            4,
            InventoryOwnerType.Character,
            characterId.Value,
            characterId,
            InventoryContainerType.Main,
            1,
            itemId: 1,
            value: 77);
        var cargo = StorageItem(
            5,
            InventoryOwnerType.Account,
            accountId.Value,
            characterId,
            InventoryContainerType.AccountCargo,
            3,
            itemId: 203);
        var repository = new StubRepository(
            new CharacterInventoryEntryStorageRecord(
                accountId,
                characterId,
                [equipment, mainLater, runtime, mainEarlier],
                [new InventoryContainerParameter(characterId, InventoryContainerType.PersonalCargo, 48)],
                [new InventoryRuntimeValueState(1, 1, 77)],
                [
                    new InventoryItemValueStorageRecord(
                        characterId, InventoryItemValueListType.Effect, 2, 9002, 92),
                    new InventoryItemValueStorageRecord(
                        characterId, InventoryItemValueListType.Cooldown, 3, 8003, 83),
                    new InventoryItemValueStorageRecord(
                        characterId, InventoryItemValueListType.Cooldown, 1, 8001, 81),
                ],
                [
                    new InventoryEquipmentLockStorageRecord(
                        characterId, 9, InventoryContainerType.Equipment, 8, 1, 0),
                ],
                [new CharacterRentalStorageRecord(characterId, 9001, 1001, 1900000000)],
                new InventoryGoldLimitState(400_000_000, 500_000_000)),
            new AccountInventoryEntryStorageRecord(
                accountId,
                characterId,
                [cargo],
                new AccountCargoStorageState(accountId, 16, 1234),
                [new InventoryRuntimeValueState(356, 3035, 99)],
                [
                    new InventoryEquipmentLockStorageRecord(
                        characterId, 10, InventoryContainerType.AccountCargo, 3, 2, 600),
                ]));

        var characterResult = await new CharacterInventoryEntryDomainService(repository, TestRequired.NoLegacyWornItems(), containers: TestRequired.Absent<Dfo.Server.Abstractions.Inventory.ICharacterContainerDomainService>()).LoadAsync(
            accountId,
            characterId,
            CancellationToken.None);
        var accountResult = await new AccountInventoryEntryDomainService(repository, containers: TestRequired.Absent<Dfo.Server.Abstractions.Inventory.ICharacterContainerDomainService>()).LoadAsync(
            accountId,
            characterId,
            CancellationToken.None);

        Assert.Equal(
            [
                InventoryContainerType.Main,
                InventoryContainerType.Avatar,
                InventoryContainerType.PersonalCargo,
                InventoryContainerType.Equipment,
                InventoryContainerType.Pet,
                InventoryContainerType.GuildMedal,
            ],
            characterResult.Containers.Select(container => container.ContainerType));
        Assert.Equal([1, 4, 9], characterResult.Containers[0].Items.Select(item => item.SlotIndex));
        Assert.Empty(characterResult.Containers[1].Items);
        Assert.Equal((ushort)48, characterResult.Containers[2].Parameter);
        Assert.Equal([8], characterResult.Containers[3].Items.Select(item => item.SlotIndex));
        Assert.Empty(characterResult.Containers[4].Items);
        var runtimeValue = Assert.Single(characterResult.VirtualResources);
        Assert.Equal(new InventoryRuntimeValueState(1, 1, 77), runtimeValue);
        Assert.Equal([1, 3], characterResult.ItemValues.Cooldowns.Select(item => item.SortOrder));
        Assert.Equal([2], characterResult.ItemValues.Effects.Select(item => item.SortOrder));
        Assert.Equal(
            [new InventoryEquipmentLockState(9, InventoryContainerType.Equipment, 8, 1, 0)],
            characterResult.EquipmentLocks);
        Assert.Equal(
            new CharacterRentalItemState(9001, 1001, 1900000000),
            Assert.Single(characterResult.Rentals.Items));
        Assert.Equal(new InventoryGoldLimitState(400_000_000, 500_000_000), characterResult.GoldLimits);

        Assert.Equal(accountId, accountResult.AccountId);
        Assert.Equal(InventoryContainerType.AccountCargo, accountResult.Cargo.Container.ContainerType);
        Assert.Equal([3], accountResult.Cargo.Container.Items.Select(item => item.SlotIndex));
        Assert.Equal(
            [new InventoryEquipmentLockState(10, InventoryContainerType.AccountCargo, 3, 2, 600)],
            accountResult.Cargo.EquipmentLocks);
        Assert.Equal((ushort)16, accountResult.Cargo.SelectionKey);
        Assert.Equal(1234, accountResult.Cargo.Value32);
        Assert.Equal(
            new InventoryRuntimeValueState(356, 3035, 99),
            Assert.Single(accountResult.VirtualResources));
    }

    [Fact]
    public async Task CharacterEntry_InventoryFailurePreservesPreviouslyPublishedCharacter()
    {
        var accountId = new AccountId(42);
        var previous = Character(501, 1);
        var selected = Character(502, 2);
        var active = new StatefulActiveCharacterDomainService(accountId, previous);
        var entry = EntryServices.Create(
            new StubCharacterDomainService(selected),
            new FailingInventoryEntryService(),
            new StubCharacterEntryStateDomainService(EmptyCharacterEntry(selected.Identity.CharacterId)),
            new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)));

        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await entry.EnterAsync(accountId, 2, StubChannelEntryPolicy.GeneralChannel, CancellationToken.None));

        Assert.Same(previous, active.GetRequired(accountId));
        Assert.Equal(0, active.PublishCount);
    }

    /// <remarks>
    /// A refusal must leave no trace. Publication is the observable that matters, because a
    /// published character is what every later stage reads.
    /// </remarks>
    [Fact]
    public async Task CharacterEntry_RefusedByTheChannelPublishesNothing()
    {
        var accountId = new AccountId(44);
        var previous = Character(601, 1);
        var selected = Character(602, 2);
        var active = new StatefulActiveCharacterDomainService(accountId, previous);
        var refusal = new ChannelAdmissionRefusal(0xFD, "level too low");
        var entry = EntryServices.Create(
            new StubCharacterDomainService(selected),
            new NotReachedInventoryEntryService(),
            new StubCharacterEntryStateDomainService(EmptyCharacterEntry(selected.Identity.CharacterId)),
            new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)),
            channels: new StubChannelEntryPolicy(refusal));

        var error = await Assert.ThrowsAsync<ChannelAdmissionRefusedException>(async () =>
            await entry.EnterAsync(
                accountId,
                2,
                StubChannelEntryPolicy.RestrictedChannel,
                CancellationToken.None));

        Assert.Equal(refusal, error.Refusal);
        Assert.Equal(StubChannelEntryPolicy.RestrictedChannel, error.Channel);
        Assert.Same(previous, active.GetRequired(accountId));
        Assert.Equal(0, active.PublishCount);
    }

    [Fact]
    public async Task CharacterEntry_FreeDuelUsesIndependentSkillsWhileOrdinaryKeepsNormalProfile()
    {
        var accountId = new AccountId(440);
        var selected = Character(6020, 2);
        var normal = EmptyCharacterEntry(selected.Identity.CharacterId) with
        {
            Skills = new CharacterSkillsEntryState(
                [new CharacterSkillPageState(0, [new CharacterSkillState(3, 777, 2, [])])],
                [new CharacterSkillPointSlotState(4, 55)],
                new CharacterSkillPointBasisState(6, 7),
                [new DarkKnightComboEntryState(0, [1, 2, 3])], [11, 12]),
        };
        var pvp = normal.Skills with
        {
            Pages = [new CharacterSkillPageState(0, [new CharacterSkillState(9, 888, 4, [])]),
                new CharacterSkillPageState(1, [])],
            ProtocolMirror = new CharacterSkillProtocolMirrorState(
                ushort.MaxValue, ushort.MaxValue, ushort.MaxValue, ushort.MaxValue),
        };
        var entry = EntryServices.Create(
            new StubCharacterDomainService(selected),
            new StubInventoryEntryService(EmptyInventory(accountId, selected.Identity.CharacterId)),
            new StubCharacterEntryStateDomainService(normal), new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)), skillPoints: new NormalSkillSource(),
            skillInitializer: new FixedPvpSkills(pvp), placement: new DuelAwarePlacement());

        var ordinary = await entry.EnterAsync(
            accountId, 2, StubChannelEntryPolicy.GeneralChannel, CancellationToken.None);
        var duel = await entry.EnterAsync(
            accountId, 2, StubChannelEntryPolicy.FreeDuelChannel, CancellationToken.None);

        Assert.Equal((ushort)777, Assert.Single(ordinary.CharacterEntry.Skills.Pages[0].Skills).SkillId);
        Assert.Equal(normal.Public.Extras.SkillTreeIndex, ordinary.CharacterEntry.Public.Extras.SkillTreeIndex);
        var ordinaryPoints = Assert.IsType<CharacterSkillProtocolMirrorState>(ordinary.CharacterEntry.Skills.ProtocolMirror);
        Assert.Equal((ushort)888, Assert.Single(duel.CharacterEntry.Skills.Pages[0].Skills).SkillId);
        Assert.Equal(1, duel.CharacterEntry.Public.Extras.SkillTreeIndex);
        var duelPoints = Assert.IsType<CharacterSkillProtocolMirrorState>(duel.CharacterEntry.Skills.ProtocolMirror);
        Assert.Equal(ordinaryPoints.Page0Sp - 20, duelPoints.Page0Sp);
        Assert.Equal((ushort)106, duelPoints.Page1Sp);
        Assert.Equal((ushort)17, duelPoints.Page0Tp);
        Assert.Equal(normal.Skills.SkillPointSlots, duel.CharacterEntry.Skills.SkillPointSlots);
        Assert.Equal(normal.Skills.SkillPointBasis, duel.CharacterEntry.Skills.SkillPointBasis);
        Assert.Equal(normal.Skills.DarkKnightCombos, duel.CharacterEntry.Skills.DarkKnightCombos);
        Assert.Equal(normal.Skills.KnightShieldDeck, duel.CharacterEntry.Skills.KnightShieldDeck);
    }

    [Fact]
    public async Task CharacterEntry_OrdinarySelectionReconcilesExpiredExpertSkillsAndReloadsTypedTruth()
    {
        var accountId = new AccountId(441);
        var selected = Character(6022, 2);
        var before = EmptyCharacterEntry(selected.Identity.CharacterId) with
        {
            Skills = new CharacterSkillsEntryState(
                [new CharacterSkillPageState(0, [new CharacterSkillState(3, 777, 4, [])])], [],
                new CharacterSkillPointBasisState(0, 0), null, null),
        };
        var after = before with
        {
            Skills = before.Skills with
            {
                Pages = [new CharacterSkillPageState(0, [new CharacterSkillState(3, 777, 2, [])])]
            }
        };
        var reconciliation = new ChangedExpertReconciliation();
        var entry = EntryServices.Create(
            new StubCharacterDomainService(selected),
            new StubInventoryEntryService(EmptyInventory(accountId, selected.Identity.CharacterId)),
            new ReloadingCharacterEntryStateDomainService(before, after),
            new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)), skillPoints: new NormalSkillSource(),
            expertContracts: new FixedExpertContracts(), expertSkillReconciliation: reconciliation);

        var result = await entry.EnterAsync(
            accountId, 2, StubChannelEntryPolicy.GeneralChannel, CancellationToken.None);

        Assert.Equal(1, reconciliation.Calls);
        Assert.Equal((byte)2, Assert.Single(result.CharacterEntry.Skills.Pages[0].Skills).Level);
    }

    /// <summary>
    /// The writes the preparation made before its snapshot run as the selection's participants, through the production
    /// coordinator, in the order they ran inside it, and each reads what the one before it left: the character the
    /// dungeon effects read again is the one every later write and the snapshot see -- the achievements and daily
    /// challenges at its level, the expert skill reconciliation over its skills and rules, the skill group seeded for
    /// it -- and the snapshot reads the group's pages only after they were seeded.
    /// </summary>
    [Fact]
    public async Task Writes_before_the_snapshot_run_in_order_and_each_reads_what_the_one_before_left()
    {
        var accountId = new AccountId(449);
        var selected = Character(6030, 2);
        var recovered = selected with { Progression = selected.Progression with { Level = 50 } };
        var log = new List<string>();
        var characters = ProtocolAlgorithmFixture.Decorate<ICharacterRosterDomainService>(new StubCharacterDomainService(selected),
            (method, _) =>
            {
                if (method.Name != nameof(ICharacterRosterDomainService.LoadForSelectionAsync)) return (false, null);
                log.Add("reload");
                return (true, ValueTask.FromResult(recovered));
            });
        var skillPoints = new LoggedSkillPoints(log, new NormalSkillSource());
        var groups = new LoggedPvpSkills(log);
        var characterEntries = new LoggedCharacterEntries(log, EmptyCharacterEntry(selected.Identity.CharacterId));
        var entry = EntryServices.Create(characters,
            new StubInventoryEntryService(EmptyInventory(accountId, selected.Identity.CharacterId)),
            characterEntries, new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)),
            skillPoints: skillPoints, skillInitializer: groups, placement: new DuelAwarePlacement());
        var rules = new CharacterEntryPreparationRuleService(skillPoints, new FixedExpertContracts(),
            new StubCreatureEquipmentLifetimeSource(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<CharacterEntryPreparationRuleService>.Instance);
        var channel = StubChannelEntryPolicy.FreeDuelChannel;

        var result = await EntryPreparationDriver.PrepareAsync(entry.Preparation, accountId,
            await entry.PreflightAsync(accountId, 2, channel, CancellationToken.None), channel, CancellationToken.None,
            new DungeonEffectEntryRecoveryDomainService(new RecoveringEffects(log), characters),
            TestRequired.Absent<IEquipmentLockDomainService>((method, _) =>
                Logged(log, method, nameof(IEquipmentLockDomainService.CompleteAtEntryAsync), "equipment-locks", ValueTask.CompletedTask)),
            TestRequired.Absent<Dfo.Server.Abstractions.Achievements.IAchievementDomainService>((method, args) => method.Name switch
            {
                nameof(Dfo.Server.Abstractions.Achievements.IAchievementDomainService.PrepareAsync) =>
                    Logged(log, method, method.Name, $"achievements:{args![1]}", ValueTask.CompletedTask),
                nameof(Dfo.Server.Abstractions.Achievements.IAchievementDomainService.UnlockSatisfiedAchievementsAsync) =>
                    Logged(log, method, method.Name, "unlock", ValueTask.FromResult<IReadOnlyList<int>>([])),
                _ => null,
            }),
            TestRequired.Absent<Dfo.Server.Abstractions.Achievements.ITitleBookDomainService>((method, _) =>
                Logged(log, method, nameof(Dfo.Server.Abstractions.Achievements.ITitleBookDomainService.PrepareAsync), "titles",
                    ValueTask.CompletedTask)),
            TestRequired.Absent<Dfo.Server.Abstractions.Quests.IDailyChallengeDomainService>((method, args) =>
                Logged(log, method, nameof(Dfo.Server.Abstractions.Quests.IDailyChallengeDomainService.PrepareAsync),
                    $"daily:{args![1]}", ValueTask.FromResult(false))),
            TimeProvider.System,
            new ExpertSkillEntryReconciliationDomainService(characterEntries, rules, new LoggedReconciliation(log)),
            new CharacterSkillGroupEntryDomainService([groups]));

        Assert.Equal(
            ["recover", "reload", "equipment-locks", "achievements:50", "unlock", "titles", "daily:50",
                "entry", "skill-points:50", "reconcile", "seed:50"],
            log.Take(11));
        Assert.True(log.IndexOf("read-group") > log.IndexOf("seed:50"));
        Assert.Contains("entry", log.Skip(11));
        Assert.Same(recovered, result.Character);
        Assert.Equal(1, result.CharacterEntry.Public.Extras.SkillTreeIndex);
    }

    private static object? Logged(List<string> log, System.Reflection.MethodInfo method, string name, string entry, object answer)
    {
        if (method.Name != name) return null;
        log.Add(entry);
        return answer;
    }

    private sealed class RecoveringEffects(List<string> log) : IDungeonPersistentEffectRecoveryRepository
    {
        public ValueTask<DungeonPersistentEffectRecoveryOutcome> RecoverAsync(
            AccountId accountId, CharacterId characterId, CancellationToken cancellationToken)
        {
            log.Add("recover");
            return ValueTask.FromResult(new DungeonPersistentEffectRecoveryOutcome(1, 0, 0, 0));
        }
    }

    private sealed class LoggedSkillPoints(List<string> log, ISkillPointDefinitionSource inner) : ISkillPointDefinitionSource
    {
        public ValueTask<SkillPointDefinitionSet> GetAsync(byte job, byte packedGrowType, byte characterLevel,
            IReadOnlyCollection<int> learnedSkillIds, CancellationToken cancellationToken)
        {
            log.Add($"skill-points:{characterLevel}");
            return inner.GetAsync(job, packedGrowType, characterLevel, learnedSkillIds, cancellationToken);
        }
    }

    private sealed class LoggedCharacterEntries(List<string> log, CharacterEntryState state) : ICharacterEntryStateDomainService
    {
        public ValueTask<CharacterEntryState> LoadAsync(AccountId accountId, CharacterId characterId, CancellationToken cancellationToken)
        {
            log.Add("entry");
            return ValueTask.FromResult(state);
        }
    }

    private sealed class LoggedReconciliation(List<string> log) : IExpertSkillContractReconciliationRepository
    {
        public ValueTask<bool> ReconcileAsync(AccountId accountId, CharacterId characterId, IReadOnlySet<int> premiumTypes,
            IReadOnlyDictionary<int, SkillPointCostDefinition> definitions, IReadOnlyDictionary<int, byte> freeBaseline,
            CancellationToken cancellationToken)
        {
            log.Add("reconcile");
            return ValueTask.FromResult(false);
        }
    }

    private sealed class LoggedPvpSkills(List<string> log) : ICharacterSkillGroupInitializer, ICharacterSkillGroupReader
    {
        public SkillGroup Group => SkillGroup.Duel;

        public ValueTask InitializeAsync(AccountId accountId, ActiveCharacterState character, CancellationToken cancellationToken)
        {
            log.Add($"seed:{character.Progression.Level}");
            return ValueTask.CompletedTask;
        }

        public ValueTask<(IReadOnlyList<CharacterSkillPageState> Pages, int SkillTreeIndex)> ReadAsync(
            AccountId accountId, ActiveCharacterState character, CancellationToken cancellationToken)
        {
            log.Add("read-group");
            return ValueTask.FromResult<(IReadOnlyList<CharacterSkillPageState>, int)>(([], 1));
        }
    }

    [Fact]
    public async Task InitialDuelSkillPages_PreserveInitialOrderAndUseDarkKnightGroupAllocation()
    {
        var darkKnight = Character(6021, 3) with
        {
            Identity = Character(6021, 3).Identity with { Job = 9 },
        };
        var rules = new CharacterEntryPreparationRuleService(
            new AllocationSkillSource(), new UnusedExpertContracts(), new UnusedCreatureLifetimes(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<CharacterEntryPreparationRuleService>.Instance);
        var result = await rules.InitialDuelSkillPagesAsync(darkKnight.Identity.Job, darkKnight.Identity.GrowType,
            darkKnight.Progression.Level, CancellationToken.None);

        Assert.Equal([(short)0, (short)102, (short)150],
            result[0].Skills.Select(value => value.Slot));
        Assert.Equal([(ushort)100, (ushort)101, (ushort)102],
            result[0].Skills.Select(value => value.SkillId));
        Assert.Equal(result[0].Skills, result[1].Skills);
    }

    [Fact]
    public async Task CharacterEntry_AdmittedByTheChannelPublishesTheSelectedCharacter()
    {
        var accountId = new AccountId(45);
        var selected = Character(603, 3);
        var active = new StatefulActiveCharacterDomainService(accountId, Character(604, 1));
        var entry = EntryServices.Create(
            new StubCharacterDomainService(selected),
            new StubInventoryEntryService(EmptyInventory(accountId, selected.Identity.CharacterId)),
            new StubCharacterEntryStateDomainService(EmptyCharacterEntry(selected.Identity.CharacterId)),
            new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)));

        var result = await entry.EnterAsync(
            accountId,
            3,
            StubChannelEntryPolicy.RestrictedChannel,
            CancellationToken.None);

        Assert.Same(selected, result.Character);
        Assert.Contains(result.Roster!.Characters, value => value.CharacterId == selected.Identity.CharacterId);
        Assert.Equal(new CharacterId(604), active.GetRequired(accountId).Identity.CharacterId);
        Assert.Equal(0, active.PublishCount);
    }

    [Fact]
    public async Task CharacterEntry_FinalResultFailurePreservesPreviouslyPublishedCharacter()
    {
        var accountId = new AccountId(47);
        var previous = Character(605, 1);
        var selected = Character(606, 3);
        var active = new StatefulActiveCharacterDomainService(accountId, previous);
        var entry = EntryServices.Create(
            new StubCharacterDomainService(selected),
            new StubInventoryEntryService(EmptyInventory(accountId, selected.Identity.CharacterId)),
            new StubCharacterEntryStateDomainService(EmptyCharacterEntry(selected.Identity.CharacterId)),
            new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)),
            timeProvider: new FailingTimeProvider());

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await entry.EnterAsync(
                accountId,
                3,
                StubChannelEntryPolicy.GeneralChannel,
                CancellationToken.None));

        Assert.Same(previous, active.GetRequired(accountId));
        Assert.Equal(0, active.PublishCount);
    }

    /// <remarks>
    /// One per required source class added by this work. A source that failed after
    /// publication would leave a character published with an incomplete entry, and every
    /// later stage would read that entry as complete.
    /// </remarks>
    public static TheoryData<string> FailingSources => ["content", "placement", "session"];

    [Theory]
    [MemberData(nameof(FailingSources))]
    public async Task CharacterEntry_FailsBeforePublicationWhenARequiredSourceIsUnavailable(
        string failingSource)
    {
        var accountId = new AccountId(46);
        var previous = Character(701, 1);
        var selected = Character(702, 2);
        var active = new StatefulActiveCharacterDomainService(accountId, previous);
        var entry = EntryServices.Create(
            new StubCharacterDomainService(selected),
            new StubInventoryEntryService(EmptyInventory(accountId, selected.Identity.CharacterId)),
            new StubCharacterEntryStateDomainService(EmptyCharacterEntry(selected.Identity.CharacterId)),
            new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)),
            worldContent: failingSource is "content" ? new FailingWorldContentEntryRuleService() : null,
            placement: failingSource is "placement" ? new FailingEntryPlacementRuleService() : null,
            sessionAdjacent: failingSource is "session" ? new FailingSessionAdjacentEntryDomainService() : null);

        await Assert.ThrowsAnyAsync<Exception>(async () =>
            await entry.EnterAsync(
                accountId,
                2,
                StubChannelEntryPolicy.GeneralChannel,
                CancellationToken.None));

        Assert.Same(previous, active.GetRequired(accountId));
        Assert.Equal(0, active.PublishCount);
    }

    [Fact]
    public async Task CharacterEntry_ComposesInventoryOutsideActiveCharacterState()
    {
        var accountId = new AccountId(43);
        var selected = Character(503, 3);
        var inventory = EmptyInventory(accountId, selected.Identity.CharacterId);
        var active = new StatefulActiveCharacterDomainService();
        var entry = EntryServices.Create(
            new StubCharacterDomainService(selected),
            new StubInventoryEntryService(inventory),
            new StubCharacterEntryStateDomainService(EmptyCharacterEntry(selected.Identity.CharacterId)),
            new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)));

        var result = await entry.EnterAsync(accountId, 3, StubChannelEntryPolicy.GeneralChannel, CancellationToken.None);

        Assert.Same(selected, result.Character);
        Assert.Equal(selected.Identity.CharacterId, result.CharacterEntry.CharacterId);
        Assert.Same(inventory.CharacterInventory, result.CharacterInventory);
        Assert.Same(inventory.AccountInventory, result.AccountInventory);
        Assert.Equal(accountId, result.Account.AccountId);
        Assert.Equal(0, active.PublishCount);
    }

    [Fact]
    public async Task CharacterEntry_CompletesSkillMirrorFromTypedLedgerDefinitions()
    {
        var accountId = new AccountId(48);
        var selected = Character(508, 3) with
        {
            Identity = Character(508, 3).Identity with { GrowType = 0x11 },
        };
        var characterEntry = EmptyCharacterEntry(selected.Identity.CharacterId) with
        {
            Skills = new CharacterSkillsEntryState(
                [new CharacterSkillPageState(0, [new CharacterSkillState(1, 100, 3, [])])],
                [], new CharacterSkillPointBasisState(5, 0), null, null),
        };
        var entry = EntryServices.Create(
            new StubCharacterDomainService(selected),
            new StubInventoryEntryService(EmptyInventory(accountId, selected.Identity.CharacterId)),
            new StubCharacterEntryStateDomainService(characterEntry),
            new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)),
            skillPoints: new PopulatedSkillPointDefinitionSource());

        var result = await entry.EnterAsync(
            accountId, 3, StubChannelEntryPolicy.GeneralChannel, CancellationToken.None);

        Assert.Equal(new CharacterSkillProtocolMirrorState(85, 105, 0, 0),
            result.CharacterEntry.Skills.ProtocolMirror);
    }

    [Fact]
    public async Task CharacterEntry_CharacterStateFailurePreservesPreviouslyPublishedCharacter()
    {
        var accountId = new AccountId(44);
        var previous = Character(504, 4);
        var selected = Character(505, 5);
        var active = new StatefulActiveCharacterDomainService(accountId, previous);
        var entry = EntryServices.Create(
            new StubCharacterDomainService(selected),
            new StubInventoryEntryService(EmptyInventory(accountId, selected.Identity.CharacterId)),
            new FailingCharacterEntryStateDomainService(),
            new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)));

        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await entry.EnterAsync(accountId, 5, StubChannelEntryPolicy.GeneralChannel, CancellationToken.None));

        Assert.Same(previous, active.GetRequired(accountId));
        Assert.Equal(0, active.PublishCount);
    }

    [Fact]
    public async Task CharacterEntry_AccountStateFailurePreservesPreviouslyPublishedCharacter()
    {
        var accountId = new AccountId(45);
        var previous = Character(506, 5);
        var selected = Character(507, 6);
        var active = new StatefulActiveCharacterDomainService(accountId, previous);
        var entry = EntryServices.Create(
            new StubCharacterDomainService(selected),
            new StubInventoryEntryService(EmptyInventory(accountId, selected.Identity.CharacterId)),
            new StubCharacterEntryStateDomainService(EmptyCharacterEntry(selected.Identity.CharacterId)),
            new FailingAccountEntryStateDomainService());

        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await entry.EnterAsync(accountId, 6, StubChannelEntryPolicy.GeneralChannel, CancellationToken.None));

        Assert.Same(previous, active.GetRequired(accountId));
        Assert.Equal(0, active.PublishCount);
    }

    private static ItemReference StorageItem(
        int identity,
        InventoryOwnerType ownerType,
        int ownerId,
        CharacterId? characterId,
        InventoryContainerType containerType,
        int slot,
        int itemId,
        int value = 1) =>
        new(new object(), ownerType == InventoryOwnerType.Character
                ? ContainerId.ForCharacter(new(ownerId), containerType)
                : ContainerId.ForAccount(new(ownerId), containerType), slot, 0,
            ItemSnapshot.FromCore(Core(itemId, value), false, new(identity)));

    private static InventoryItemCoreState Core(int itemId, int value, byte itemKind = 1) => new(
        itemKind,
        itemId,
        value,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        -1,
        new ChronicleOptionState(0, 0, 0, 0, 0),
        new ChronicleOptionState(0, 0, 0, 0, 0),
        0,
        0,
        0,
        0,
        0,
        new RandomOptionState(0, 0, 0),
        new RandomOptionState(0, 0, 0),
        new RandomOptionState(0, 0, 0),
        0,
        0xFF,
        0,
        new RandomOptionState(0, 0, 0),
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0);

    /// <summary>
    /// The spawn is written onto the character and stored, when the channel keeps positions.
    /// </summary>
    /// <remarks>
    /// Driven against the real spawn service on purpose. The select-character lifecycle
    /// tests drive a stand-in that carries its own copy of this act, so they would keep passing if
    /// the production one lost its channel check or stopped stamping the character.
    /// </remarks>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlaceAtSpawn_StampsTheCharacterAndStoresOnlyWhenTheChannelKeepsPositions(
        bool persists)
    {
        var accountId = new AccountId(77);
        var selected = Character(701, 1);
        var positions = new RecordingPositions();
        var entry = EntryServices.Create(
            new StubCharacterDomainService(selected),
            new StubInventoryEntryService(EmptyInventory(accountId, selected.Identity.CharacterId)),
            new StubCharacterEntryStateDomainService(EmptyCharacterEntry(selected.Identity.CharacterId)),
            new StubAccountEntryStateDomainService(EmptyAccountEntry(accountId)));
        var prepared = await entry.EnterAsync(
            accountId, 1, StubChannelEntryPolicy.GeneralChannel, CancellationToken.None);
        var session = SelectedSessionIdentity.Create(
            accountId,
            selected.Identity.CharacterId,
            new NetworkConnectionId("Game:place"),
            1,
            StubChannelEntryPolicy.GeneralChannel.ListenerPort);
        var subject = prepared with
        {
            World = prepared.World with
            {
                Channel = prepared.World.Channel with { PersistsPosition = persists },
            },
        };

        var placed = await new SelectCharacterSpawnService(positions, new DefaultSpawn())
            .PlaceAtSpawnAsync(session, subject, CancellationToken.None);

        var spawn = subject.World.Channel.Spawn;
        var expected = new CharacterPositionState(
            spawn.TownId, spawn.AreaId, spawn.X, spawn.Y, spawn.Direction);
        Assert.Equal(expected, placed.Character.Position);
        Assert.Equal(persists ? expected : null, positions.Persisted);
    }

    private sealed class DefaultSpawn : ISelectCharacterSpawnOverrideDomainService
    {
        public ValueTask<EntrySpawnState> ResolveAsync(SelectedSessionIdentity session, SelectCharacterResult prepared,
            CancellationToken cancellationToken) => ValueTask.FromResult(prepared.World.Channel.Spawn);
    }

    private sealed class RecordingPositions : ISelectedSessionPositionPersistence
    {
        public CharacterPositionState? Persisted { get; private set; }

        public ValueTask PersistAsync(
            AccountId accountId, CharacterId characterId, CharacterPositionState position,
            CancellationToken cancellationToken)
        {
            Persisted = position;
            return ValueTask.CompletedTask;
        }
    }

    private static ActiveCharacterState Character(int id, ushort slot) => new(
        new CharacterIdentityState(new CharacterId(id), slot, [0x41], 1, 0),
        new CharacterProgressionState(10, 100),
        new CharacterFatigueState(156, 0),
        new CharacterPositionState(1, 1, 10, 20, 0),
        DateTimeOffset.UnixEpoch);

    private static TestInventoryEntryState EmptyInventory(AccountId accountId, CharacterId characterId) => new(
        new CharacterInventoryEntryState(
            characterId,
            [],
            [],
            new CharacterItemValueEntryState([], []),
            [],
            new CharacterRentalEntryState([]),
            new InventoryGoldLimitState(0, 0)),
        new AccountInventoryEntryState(
            accountId,
            new AccountCargoEntryState(
                accountId,
                new InventoryContainerState(InventoryContainerType.AccountCargo, 0, []),
                [],
                0,
                0),
            []));

    private static CharacterEntryState EmptyCharacterEntry(CharacterId characterId) => new(
        characterId,
        new CharacterPublicEntryState(
            new CharacterConditionStorageRecord(0, 0, 0, 0, 0, 0, 0, 0, 0, CreatureBuffer: []),
            new CharacterSettingsStorageRecord(0),
            new CharacterPvpStandingStorageRecord([]),
            new CharacterExpertJobStorageRecord(0, 0),
            new CharacterDerivedStatsStorageRecord(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            new CharacterGuildStandingStorageRecord(0, 0),
            new CharacterEntryExtrasState(-1, 0, 0, default, 0, 0, [], (0, 0, 0, 0), []),
            0, 0),
        new CharacterSettingsEntryState([], [], 0),
        new CharacterSkillsEntryState(
            [], [], new CharacterSkillPointBasisState(0, 0), null, null),
        new CharacterQuestEntryState([], [], [], new byte[30_000]),
        new CharacterProgressionEntryState(
            [], 0, 255, 0, 0, 0, 0, 0, 0, false, 1, [], new byte[6], [], [], [], []),
        new CharacterFeaturesEntryState(
            [],
            new CharacterCollectionsEntryState([], [], []),
            new CharacterExpertJobEntryState(0, 0, 0, 0, 0, []),
            new CharacterMailboxEntryState(0, []),
            []));

    private static AccountEntryState EmptyAccountEntry(AccountId accountId) => new(
        accountId,
        new AccountSettingsEntryState([], [], [], 0, null),
        new AccountWalletEntryState(0, 0, 0, 0),
        new AccountEntitlementEntryState([]),
        new AccountProgressionEntryState(0, 0, new AccountAdventureEntryState([]), []),
        new AccountRelationCompatibilityEntryState([], [], [], 0));

    private sealed class StubRepository(
        CharacterInventoryEntryStorageRecord characterRecord,
        AccountInventoryEntryStorageRecord accountRecord)
        : ICharacterInventoryEntryRepository, IAccountInventoryEntryRepository
    {
        public ValueTask<CharacterInventoryEntryStorageRecord> LoadCharacterAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) => ValueTask.FromResult(characterRecord);

        public ValueTask<AccountInventoryEntryStorageRecord> LoadAccountAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) => ValueTask.FromResult(accountRecord);
    }

    private sealed class StubCharacterDomainService(ActiveCharacterState state) : ICharacterDomainService, ICharacterRosterDomainService
    {

        public ICharacter Get(CharacterId characterId) =>
            throw new NotSupportedException("This stand-in answers no questions about a character.");
        public ValueTask<AccountCharacterRoster> GetAccountRosterAsync(
            AccountId accountId,
            CancellationToken cancellationToken) => ValueTask.FromResult(new AccountCharacterRoster(
                accountId,
                24,
                [new CharacterSummary(
                    state.Identity.CharacterId,
                    state.Identity.SlotIndex,
                    state.Identity.Name,
                    state.Identity.Job,
                    state.Identity.GrowType,
                    state.Progression.Level,
                    0,
                    null)]));
        // It refused until the entry burst started drawing the roster, and "this stand-in draws no
        // roster" was a statement about the production path rather than about the stand-in. The
        // character these cases enter with wears nothing the roster draws, so an empty appearance is
        // what the real listing would answer -- and these cases are about lifecycle and ordering,
        // not about what anybody is wearing.
        public ValueTask<AccountCharacterRoster> GetAccountRosterWithAppearanceAsync(
            AccountId accountId,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(new AccountCharacterRoster(accountId, 24,
                [new CharacterSummary(
                    state.Identity.CharacterId,
                    state.Identity.SlotIndex,
                    state.Identity.Name,
                    state.Identity.Job,
                    state.Identity.GrowType,
                    state.Progression.Level,
                    0,
                    [])]));

        public ValueTask<ActiveCharacterState> LoadForSelectionAsync(
            AccountId accountId,
            ushort slotIndex,
            CancellationToken cancellationToken) => ValueTask.FromResult(state);

        public ValueTask<bool> SwapRosterPositionsAsync(AccountId account, uint source, uint destination, CancellationToken ct) =>
            throw new NotSupportedException();

        public ValueTask<ActiveCharacterState> LoadByRosterPositionAsync(
            AccountId accountId,
            ushort rosterIndex,
            CancellationToken cancellationToken) => ValueTask.FromResult(state);

        // Entry inventory never creates or removes characters.
        public ValueTask<CharacterNameStatus> CheckNameAsync(
            byte[] rawName,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<CharacterCreationResult> CreateCharacterAsync(
            AccountId accountId,
            byte job,
            byte[] rawName,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<CharacterDeletionResult> DeleteCharacterAsync(
            AccountId accountId,
            ushort slotIndex,
            byte[] rawName,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class StubInventoryEntryService(TestInventoryEntryState state)
        : ITestInventoryEntryServices
    {
        ValueTask<CharacterInventoryEntryState> ICharacterInventoryEntryDomainService.ReadCurrentAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) => ((ICharacterInventoryEntryDomainService)this).LoadAsync(accountId, characterId, cancellationToken);
        ValueTask<CharacterInventoryEntryState> ICharacterInventoryEntryDomainService.LoadAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) => ValueTask.FromResult(state.CharacterInventory);

        ValueTask<AccountInventoryEntryState> IAccountInventoryEntryDomainService.LoadAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) => ValueTask.FromResult(state.AccountInventory);
    }

    private sealed class FailingInventoryEntryService : ITestInventoryEntryServices
    {
        ValueTask<CharacterInventoryEntryState> ICharacterInventoryEntryDomainService.ReadCurrentAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) => ((ICharacterInventoryEntryDomainService)this).LoadAsync(accountId, characterId, cancellationToken);
        ValueTask<CharacterInventoryEntryState> ICharacterInventoryEntryDomainService.LoadAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) =>
            ValueTask.FromException<CharacterInventoryEntryState>(
                new InvalidDataException("malformed inventory"));

        ValueTask<AccountInventoryEntryState> IAccountInventoryEntryDomainService.LoadAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Account inventory must not load after character inventory failure.");
    }

    private sealed class NotReachedInventoryEntryService : ITestInventoryEntryServices
    {
        ValueTask<CharacterInventoryEntryState> ICharacterInventoryEntryDomainService.ReadCurrentAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) => ((ICharacterInventoryEntryDomainService)this).LoadAsync(accountId, characterId, cancellationToken);
        ValueTask<CharacterInventoryEntryState> ICharacterInventoryEntryDomainService.LoadAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Inventory must not load after channel refusal.");

        ValueTask<AccountInventoryEntryState> IAccountInventoryEntryDomainService.LoadAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Inventory must not load after channel refusal.");
    }

    private sealed record TestInventoryEntryState(
        CharacterInventoryEntryState CharacterInventory,
        AccountInventoryEntryState AccountInventory);

    private sealed class FailingTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() =>
            throw new InvalidOperationException("Clock is unavailable.");
    }

    private sealed class NormalSkillSource : ISkillPointDefinitionSource
    {
        public ValueTask<SkillPointDefinitionSet> GetAsync(byte job, byte packedGrowType,
            byte characterLevel, IReadOnlyCollection<int> learnedSkillIds,
            CancellationToken cancellationToken) => ValueTask.FromResult(new SkillPointDefinitionSet(
                100, 10, [], learnedSkillIds.ToDictionary(id => id,
                    id => new SkillPointCostDefinition(id, false, [10], false, 1, 100, 0, 1, 1))));
    }

    /// <summary>Entry inputs this test's path never reads.</summary>
    private sealed class UnusedExpertContracts : IExpertSkillContractDefinitionSource
    {
        public IReadOnlySet<int> GetOverSkillPremiumTypes() => throw new NotSupportedException();
    }

    private sealed class UnusedCreatureLifetimes : ICreatureEquipmentLifetimeSource
    {
        public ValueTask<CreatureEquipmentLifetime> GetAsync(
            int itemTemplateId, DateTimeOffset preparedAt, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class AllocationSkillSource : ISkillPointDefinitionSource
    {
        public ValueTask<SkillPointDefinitionSet> GetAsync(byte job, byte packedGrowType,
            byte characterLevel, IReadOnlyCollection<int> learnedSkillIds,
            CancellationToken cancellationToken) => ValueTask.FromResult(new SkillPointDefinitionSet(
                0, 0,
                [new SkillPointGrantDefinition(100, 1, true),
                    new SkillPointGrantDefinition(101, 1, true),
                    new SkillPointGrantDefinition(102, 1, false)],
                new Dictionary<int, SkillPointCostDefinition>
                {
                    [100] = new(100, false, [], false, 0, 1, 0, 1, 1, IsActive: true),
                    [101] = new(101, false, [], false, 0, 1, 0, 1, 1, IsActive: false),
                    [102] = new(102, false, [], false, 0, 1, 0, 1, 1,
                        IsActive: true, RawGroup: 3, NumberOfGrowTypes: 4),
                }));
    }

    /// <summary>Duel pages that were seeded before: seeding writes nothing, and the read answers them.</summary>
    private sealed class FixedPvpSkills(CharacterSkillsEntryState state)
        : ICharacterSkillGroupInitializer, ICharacterSkillGroupReader
    {
        public SkillGroup Group => SkillGroup.Duel;

        public ValueTask InitializeAsync(AccountId accountId, ActiveCharacterState character, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;

        public ValueTask<(IReadOnlyList<CharacterSkillPageState> Pages, int SkillTreeIndex)> ReadAsync(
            AccountId accountId, ActiveCharacterState character, CancellationToken cancellationToken) =>
            ValueTask.FromResult((state.Pages, 1));
    }

    private sealed class FixedExpertContracts : IExpertSkillContractDefinitionSource
    {
        public IReadOnlySet<int> GetOverSkillPremiumTypes() => new HashSet<int> { 580 };
    }

    private sealed class ChangedExpertReconciliation : IExpertSkillContractReconciliationRepository
    {
        public int Calls { get; private set; }
        public ValueTask<bool> ReconcileAsync(
            AccountId accountId, CharacterId characterId, IReadOnlySet<int> premiumTypes,
            IReadOnlyDictionary<int, SkillPointCostDefinition> definitions,
            IReadOnlyDictionary<int, byte> freeBaseline, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Contains(580, premiumTypes);
            Assert.Contains(777, definitions.Keys);
            return ValueTask.FromResult(true);
        }
    }

    private sealed class DuelAwarePlacement : Dfo.Server.Abstractions.World.IEntryPlacementRuleService
    {
        public ValueTask<bool> CanRememberInnAsync(int townId, CancellationToken cancellationToken) =>
            ValueTask.FromResult(townId > 0 && townId != 17);
        public ValueTask<ChannelEntryPolicyState> ResolveAsync(ChannelEntryIdentity channel,
            int persistedTownId, CancellationToken cancellationToken) => ValueTask.FromResult(
                new ChannelEntryPolicyState(channel.ChannelId,
                    new EntrySpawnState(1, 1, 10, 20, 5, 3, channel.IsTransient),
                    !channel.IsTransient, channel.CharacterSkillGroup));
        public ValueTask<bool> CanEnterTownAsync(ChannelEntryIdentity channel, int townId,
            CancellationToken cancellationToken) => ValueTask.FromResult(true);
        public ValueTask<bool> DeclaresAreaAsync(int townId, int areaId,
            CancellationToken cancellationToken) => ValueTask.FromResult(true);
        public ValueTask<bool> IsSeriaRoomAsync(byte townId, byte areaId, CancellationToken cancellationToken) =>
            ValueTask.FromResult(false);
        public ValueTask<bool> SharesTownPresenceAsync(int townId, int areaId,
            CancellationToken cancellationToken) => ValueTask.FromResult(true);
        public bool IsHouseholdTown(int townId) => Dfo.Server.Application.World.CoupleRoomRules.IsHouseholdTown(townId);
        public int? AreaInstance(int townId, Dfo.Server.Data.Accounts.AccountId account, int? householdInstance) =>
            Dfo.Server.Application.World.CoupleRoomRules.AreaInstance(townId, householdInstance);
        public Dfo.Server.Abstractions.World.TownCrossingRefusal? RefuseCrossing(Dfo.Server.Abstractions.World.TownCrossingFacts facts) =>
            Dfo.Server.Application.World.CoupleRoomRules.RefuseCrossing(facts);
        public Dfo.Server.Data.Characters.CharacterPositionState StoredPositionAfter(
            Dfo.Server.Data.Characters.CharacterPositionState standing, Dfo.Server.Data.Characters.CharacterPositionState destination) =>
            Dfo.Server.Application.World.CoupleRoomRules.StoredPositionAfter(standing, destination);
        public Dfo.Server.Data.Characters.CharacterPositionState? StoredPositionAfterCrossing(
            Dfo.Server.Data.Characters.CharacterPositionState standing, Dfo.Server.Data.Characters.CharacterPositionState destination) =>
            StoredPositionAfter(standing, destination);
        public Dfo.Server.Abstractions.World.TownHousingChange HousingChangeOf(int fromTownId, int toTownId) =>
            Dfo.Server.Application.World.CoupleRoomRules.HousingChangeOf(fromTownId, toTownId);
    }

    private sealed class StubCharacterEntryStateDomainService(CharacterEntryState state)
        : ICharacterEntryStateDomainService
    {
        public ValueTask<CharacterEntryState> LoadAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) => ValueTask.FromResult(state);
    }

    private sealed class ReloadingCharacterEntryStateDomainService(
        CharacterEntryState before, CharacterEntryState after) : ICharacterEntryStateDomainService
    {
        private int calls;
        public ValueTask<CharacterEntryState> LoadAsync(
            AccountId accountId, CharacterId characterId, CancellationToken cancellationToken) =>
            ValueTask.FromResult(Interlocked.Increment(ref calls) == 1 ? before : after);
    }

    private sealed class PopulatedSkillPointDefinitionSource : ISkillPointDefinitionSource
    {
        public ValueTask<SkillPointDefinitionSet> GetAsync(
            byte job, byte packedGrowType, byte characterLevel,
            IReadOnlyCollection<int> learnedSkillIds, CancellationToken cancellationToken)
        {
            Assert.Equal((byte)0x11, packedGrowType);
            Assert.Equal([100], learnedSkillIds);
            return ValueTask.FromResult(new SkillPointDefinitionSet(
                100, 0,
                [new SkillPointGrantDefinition(100, 1)],
                new Dictionary<int, SkillPointCostDefinition>
                {
                    [100] = new(100, false, [10], false, 1, 10, 0, 1, 1),
                }));
        }
    }

    private sealed class FailingCharacterEntryStateDomainService : ICharacterEntryStateDomainService
    {
        public ValueTask<CharacterEntryState> LoadAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) =>
            ValueTask.FromException<CharacterEntryState>(
                new InvalidDataException("character entry state is unavailable"));
    }

    private sealed class StubAccountEntryStateDomainService(AccountEntryState state)
        : IAccountEntryStateDomainService
    {
        public ValueTask<AccountEntryState> LoadAsync(
            AccountId accountId,
            CancellationToken cancellationToken) => ValueTask.FromResult(state);

        public ValueTask<AccountSettingsEntryState> LoadSettingsAsync(
            AccountId accountId,
            CancellationToken cancellationToken) => ValueTask.FromResult(state.Settings);
    }

    private sealed class FailingAccountEntryStateDomainService : IAccountEntryStateDomainService
    {
        public ValueTask<AccountEntryState> LoadAsync(
            AccountId accountId,
            CancellationToken cancellationToken) =>
            ValueTask.FromException<AccountEntryState>(
                new InvalidDataException("account entry state is unavailable"));

        public ValueTask<AccountSettingsEntryState> LoadSettingsAsync(
            AccountId accountId,
            CancellationToken cancellationToken) =>
            ValueTask.FromException<AccountSettingsEntryState>(
                new InvalidDataException("account settings are unavailable"));
    }

    /// <summary>
    /// The account's active character as this suite needs to observe it: what it was seeded with,
    /// and whether anything published over it.
    /// </summary>
    /// <remarks>
    /// Publication no longer carries a character's standing, so the seeded state can only be
    /// displaced by a publication happening at all. Every assertion that the seed survived is
    /// therefore paired with <see cref="PublishCount"/>, which is what the displacement would be.
    /// </remarks>
    private sealed class StatefulActiveCharacterDomainService
    {
        private readonly Dictionary<AccountId, ActiveCharacterState> states = [];

        public StatefulActiveCharacterDomainService()
        {
        }

        public StatefulActiveCharacterDomainService(AccountId accountId, ActiveCharacterState state) =>
            states.Add(accountId, state);

        public int PublishCount { get; private set; }

        public void Publish(SelectedSessionIdentity session) => PublishCount++;

        public bool ClearExact(SelectedSessionIdentity session) =>
            states.Remove(session.AccountId);

        /// <summary>What this account was seeded with, for tests that assert nothing displaced it.</summary>
        public ActiveCharacterState GetRequired(AccountId accountId) => states[accountId];
    }
}
