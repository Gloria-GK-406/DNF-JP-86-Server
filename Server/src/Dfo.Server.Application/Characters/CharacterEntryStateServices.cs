using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Notices;
using Dfo.Server.Data.Notices;
using System.Buffers.Binary;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Creatures;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Application.Creatures;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Characters;

internal sealed class CharacterProfileEntryProjection : ICharacterProfileEntryProjection
{
    public (CharacterPublicEntryState Public, CharacterSettingsEntryState Settings) Build(
        CharacterProfileStorageRecord storage) =>
        (
            new CharacterPublicEntryState(
                storage.Condition,
                storage.Settings,
                storage.Pvp,
                storage.ExpertJob,
                storage.DerivedStats,
                storage.Guild,
                new CharacterEntryExtrasState(
                    storage.SkillTreeIndex,
                    storage.NameTagItemId,
                    storage.NameTagExpireTime,
                    AdventureGroupStanding.None,
                    storage.CharacterExperience,
                    storage.ExtraEquipmentSlotState,
                    storage.Dimensions,
                    storage.DimensionFlags,
                    [],
                    storage.AuraSkinSlotOpen),
                storage.Settings.UserStateBits,
                storage.CloneTitleItemId,
                new CharacterPublicIdentityEntryState(
                    storage.PvpGrade,
                    storage.PvpRatingGrade,
                    storage.UserState)),
            new CharacterSettingsEntryState(
                [.. storage.HotkeySlots],
                storage.CharacterOptionBlob is null ? null : [.. storage.CharacterOptionBlob],
                storage.Settings.UserStateBits));
}

internal sealed class CharacterSkillQuestEntryProjection : ICharacterSkillQuestEntryProjection
{
    public (CharacterSkillsEntryState Skills, CharacterQuestEntryState Quests) Build(
        CharacterSkillStorageRecord skills,
        CharacterQuestStorageRecord quests)
    {
        var pages = CharacterSkillPages.Pages(skills.Skills);
        var combos = skills.Job == 9
            ? skills.DarkKnightComboPages.OrderBy(value => value.PageIndex)
                .Select(value => new DarkKnightComboEntryState(value.PageIndex, [.. value.Body]))
                .ToArray()
            : null;
        var deck = skills.Job == KnightShieldDeck.Job
            ? Enumerable.Range(0, KnightShieldDeck.SlotCount)
                .Select(slot => skills.KnightShieldSlots
                    .FirstOrDefault(value => value.SlotIndex == slot).ShieldItemId)
                .ToArray()
            : null;
        var activeQuests = quests.ActiveQuests.OrderBy(value => value.Slot)
            .Select(value => new CharacterQuestProgressState(
                value.Slot, value.QuestId, value.TriggerValue))
            .ToArray();
        var visibility = new byte[30_000];
        foreach (var flag in quests.ClearFlags)
        {
            visibility[flag.SlotIndex] = flag.Value;
        }

        return (
            new CharacterSkillsEntryState(
                pages,
                [],
                new CharacterSkillPointBasisState(skills.BonusSp, skills.BonusTp),
                combos,
                deck),
            new CharacterQuestEntryState(
                activeQuests,
                quests.ClearFlags.Where(value => value.Value != 0)
                    .Select(value => value.SlotIndex).Order().ToArray(),
                quests.NotificationQuestIds.Order().ToArray(),
                visibility));
    }
}

internal sealed class CharacterProgressionEntryProjection : ICharacterProgressionEntryProjection
{
    public CharacterProgressionEntryState Build(CharacterProgressionStorageRecord storage)
    {
        var claimFlags = new byte[6];
        foreach (var group in storage.DailyChallenges.Where(value => value.Claimed))
        {
            claimFlags[group.GroupIndex] = 1;
        }

        return new CharacterProgressionEntryState(
            storage.GrowthWeaponStages.Select(checkedValue => checked((byte)checkedValue)).ToArray(),
            checked((byte)storage.CubeType),
            checked((byte)storage.CubeGrade),
            storage.ChampionBreakKey,
            checked((byte)storage.ChampionBreakMode),
            storage.ChampionBreakValue,
            checked((byte)storage.GoldLimitUpgradeLevel),
            0,
            0,
            storage.DailyReviveCoinClaimed,
            storage.Level,
            storage.DailyChallenges.OrderBy(value => value.GroupIndex)
                .Select(group => new CharacterDailyChallengeGroupState(
                    group.GroupIndex,
                    checked((uint)group.GroupId),
                    group.Entries.OrderBy(value => value.EntryIndex)
                        .Select(value => new CharacterDailyChallengeItemState(
                            checked((uint)value.TrackId),
                            checked((uint)value.ValueA),
                            checked((uint)value.ValueB)))
                        .ToArray(),
                    group.Claimed))
                .ToArray(),
            claimFlags,
            storage.DailyChallengeTailIds.Select(value => checked((uint)value)).ToArray(),
            storage.Schedules.OrderBy(value => value.SortOrder)
                .Select((value, index) => new CharacterScheduleCompatibilityState(
                    checked((byte)index), value.ParamA, value.ModeOrState, value.ContentId, value.ParamB))
                .ToArray(),
            storage.Dungeons.OrderBy(value => value.SortOrder)
                .Select(value => new CharacterDungeonProgressState(
                    value.DungeonId, checked((byte)value.ClearState)))
                .ToArray(),
            storage.PremiumUsageSlots.OrderBy(value => value.SlotIndex)
                .Select(value => new CharacterPremiumUsageSlotState(value.SlotIndex, value.UsedCount))
                .ToArray());
    }
}

internal sealed class CharacterFeatureEntryProjection : ICharacterFeatureEntryProjection
{
    public CharacterFeaturesEntryState Build(CharacterFeatureStorageRecord storage)
    {
        var titleBooks = Enumerable.Range(0, 5)
            .Select(category => new CharacterTitleBookCategoryState(
                checked((byte)category),
                0,
                0,
                storage.TitleBooks.Where(value => value.Category == category)
                    .OrderBy(value => value.SlotIndex)
                    .Select(DecodeTitleBookEntry)
                    .ToArray()))
            .ToArray();
        // Whatever boxes this character has stored progress for. Which boxes *exist* is a content
        // question and is settled later, in SelectCharacterPreparationService, against the archive's
        // collect-box table; inventing an index set here cannot know that and previously produced a
        // pair the archive does not declare.
        var boxes = storage.CollectionSlots
            .GroupBy(value => value.BoxIndex)
            .OrderBy(group => group.Key)
            .Select(group => new CharacterCollectionBoxProgressState(
                checked((byte)group.Key),
                group.OrderBy(value => value.SlotIndex)
                    .Select(value => new CharacterCollectionBoxSlotState(value.SlotIndex, value.ItemId))
                    .ToArray()))
            .ToArray();
        return new CharacterFeaturesEntryState(
            storage.Pets.OrderBy(value => value.SortOrder)
                .Select(value => new CharacterPetRuntimeState(
                    value.CreatureKey,
                    value.Field04,
                    checked((byte)value.ModeFlag),
                    value.ProgressValue,
                    value.Mode1Field0A,
                    value.Mode1Field0B,
                    value.FieldAfterValue,
                    [.. value.CreatureText],
                    checked((byte)value.TailFlag)))
                .ToArray(),
            new CharacterCollectionsEntryState(
                titleBooks,
                storage.Achievements.OrderBy(value => value.SortOrder)
                    .Select(value => new CharacterAchievementProgressState(
                        value.AchievementId,
                        checked((ushort)value.P1),
                        checked((ushort)value.P2),
                        checked((ushort)value.P3),
                        checked((ushort)value.P4)))
                    .ToArray(),
                boxes),
            new CharacterExpertJobEntryState(
                checked((byte)storage.ExpertJob.ProfessionType),
                checked((ushort)storage.ExpertJob.GiveupCount),
                storage.ExpertJob.DisjointMachineGrade,
                storage.ExpertJob.DisjointMachineEndurance,
                storage.ExpertJob.EnchanterEndurance,
                storage.ExpertJob.RecipeIds.Order().ToArray(), storage.ExpertProtocol),
            Dfo.Server.Application.Mail.MailboxProjection.Map(storage.Mailbox),
            storage.PvpMissions.OrderBy(value => value.SortOrder)
                .Select(value => new CharacterPvpMissionEntryState(value.MissionId, value.Progress))
                .ToArray());
    }

    private static CharacterTitleBookEntryState DecodeTitleBookEntry(
        CharacterTitleBookStorageRow row)
    {
        var core = row.ItemCore;
        return new CharacterTitleBookEntryState(
            checked((ushort)row.SlotIndex),
            BinaryPrimitives.ReadInt32LittleEndian(core.AsSpan(1)),
            BinaryPrimitives.ReadInt32LittleEndian(core.AsSpan(5)),
            core[9],
            BinaryPrimitives.ReadUInt16LittleEndian(core.AsSpan(10)),
            core[12],
            BinaryPrimitives.ReadInt32LittleEndian(core.AsSpan(13)),
            core[17],
            core[18],
            BinaryPrimitives.ReadUInt16LittleEndian(core.AsSpan(19)));
    }
}

internal sealed class CharacterEntryStateDomainService(
    ICharacterEntryStateRepository repository,
    IQuestContentRuleService questDefinitions,
    ICharacterProfileEntryProjection profiles,
    ICharacterSkillQuestEntryProjection skillQuests,
    ICharacterProgressionEntryProjection progression,
    ICharacterFeatureEntryProjection features,
    ICharacterDomainService characters, INoticeStateDomainService notices,
    IPremiumServiceDomainService premiums, IHerasQuotaDomainService heras,
    ICreatureDomainStore creatureStore, AmbientStoreAccess stores,
    IAltarDungeonDomainService altars, ITournamentDungeonDomainService tournaments,
    IClientSettingsDomainService clientSettings,
    IGoldSilverHornDomainService goldSilverHorn, IRoundTableDungeonDomainService roundTable,
    IGothicPartyDungeonDomainService gothicParty,
    IBattleshipGraciaDomainService battleship,
    IThreeKingdomsDungeonDomainService threeKingdoms, ICharacterNameTagDomainService nameTags,
    IAdventureGroupDomainService adventureGroups,
    IAccountHonorDomainService honor,
    Dfo.Server.Abstractions.Guilds.IGuildMembershipQueryDomainService guilds,
    Dfo.Server.Abstractions.Guilds.IGuildBenefitDomainService benefits,
    Dfo.Server.Abstractions.PrivateStore.IPrivateStoreQueryDomainService privateStores,
    ICharacterBusinessInventoryDomainService inventory, GuildMedalRuleService medals,
    TimeProvider clock) : ICharacterEntryStateDomainService
{
    private static readonly BusinessSlot WornMedal = A21InventoryLayout.ToBusinessSlot(A21InventoryLayout.WornGuildMedal);

    private async ValueTask<GuildMedalAura?> ActiveMedalAuraAsync(CharacterId character, Guild? guild, CancellationToken ct)
    {
        if (guild is null || guild.MedalAura == GuildMedalAura.None) return null;
        // Login projects the worn medal before the selected session registers its live containers.
        var worn = inventory.GetPersistentStore(new(InventoryOwnerType.Character, character.Value),
            BusinessInventoryOwnership.StoreOf(WornMedal.Space)).GetContainer(WornMedal.Space);
        var medal = await worn.GetAsync(WornMedal.Index, ct).ConfigureAwait(false);
        return medal is not null && await medals.SupportsAuraAsync(medal, clock.GetUtcNow(), ct).ConfigureAwait(false)
            ? guild.MedalAura : null;
    }

    public async ValueTask<CharacterEntryState> LoadAsync(
        AccountId accountId,
        CharacterId characterId,
        CancellationToken cancellationToken)
    {
        var storage = await repository.LoadAsync(accountId, characterId, cancellationToken)
            .ConfigureAwait(false);
        if (storage.AccountId != accountId || storage.CharacterId != characterId)
        {
            throw new InvalidDataException("Character entry storage returned a different owner.");
        }

        var stats = await characters.Get(characterId).BaseStatsAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException("Character no longer exists while building entry state.");
        var profile = profiles.Build(storage.Profile with
        {
            DerivedStats = CharacterBaseStatProjection.Apply(storage.Profile.DerivedStats, stats),
        });
        var skillQuest = skillQuests.Build(storage.Skill, storage.Quest);
        var specialRewardQuestIds = new List<int>();
        foreach (var clearFlag in storage.Quest.ClearFlags.Where(value => value.Value != 0))
        {
            var definition = await questDefinitions.FindAsync(clearFlag.SlotIndex, cancellationToken)
                .ConfigureAwait(false);
            if (definition?.HasSpecialRewardStatus == true)
                specialRewardQuestIds.Add(clearFlag.SlotIndex);
        }
        var membership = await guilds.FindMembershipAsync(characterId, cancellationToken).ConfigureAwait(false);
        var publicState = profile.Public with
        {
            Honor = await honor.ReadAsync(accountId, cancellationToken).ConfigureAwait(false),
            HasBlackDiamond = await premiums.For(accountId)
                .IsActiveAsync(PremiumServiceType.BlackDiamond, cancellationToken).ConfigureAwait(false),
            HasPrivateStorePermission = await privateStores.IsPermittedAsync(accountId, cancellationToken).ConfigureAwait(false),
            GuildIdentity = membership is { Guild: var guild } ? new(guild.Id, guild.Name, guild.Level, guild.Mark) : null,
            ActiveGuildMedalAura = await ActiveMedalAuraAsync(characterId, membership?.Guild, cancellationToken).ConfigureAwait(false),
            GuildAttributes = membership is null ? []
                : await benefits.ReadAttributeBonusesAsync(membership.Guild.Id, cancellationToken).ConfigureAwait(false),
            Extras = profile.Public.Extras with
            {
                SpecialRewardQuestIds = specialRewardQuestIds,
            },
        };
        var appearance = await clientSettings.ReadAppearanceAsync(accountId, checked((byte)publicState.VisibilityBits), cancellationToken).ConfigureAwait(false);
        publicState = publicState with { VisibilityBits = appearance.VisibilityBits,
            Settings = publicState.Settings with { UserStateBits = appearance.VisibilityBits } };
        var tag = await nameTags.ReadEffectiveAsync(accountId, characterId, cancellationToken).ConfigureAwait(false);
        // The adventure group is the account's, worked out now; USERINFO 1 and 3 and the entry
        // batch's 0x01BA all read it from here.
        var adventureGroup = await adventureGroups.ReadAsync(accountId, cancellationToken).ConfigureAwait(false);
        publicState = publicState with { Extras = publicState.Extras with
            { NameTagItemId = tag.ItemId, NameTagExpireTime = tag.ExpiresAtUnixSeconds, AdventureGroup = adventureGroup } };
        var remainingEntries = new List<(int DungeonId, int Remaining)>();
        remainingEntries.AddRange((await altars.ReadQuotaAsync(characterId, cancellationToken).ConfigureAwait(false))
                .Select(value => (value.DungeonId, value.Remaining)));
        remainingEntries.AddRange((await tournaments.ReadQuotaAsync(characterId, cancellationToken).ConfigureAwait(false))
                .Select(value => (value.DungeonId, value.Remaining)));
        var herasQuota = await heras.ReadQuotaAsync(characterId, cancellationToken).ConfigureAwait(false);
        remainingEntries.Add((herasQuota.DungeonId, herasQuota.Remaining));
        var quota = await goldSilverHorn.ReadQuotaAsync(characterId, cancellationToken).ConfigureAwait(false);
        remainingEntries.Add((quota.DungeonId, quota.Remaining));
        if (await roundTable.ReadStateAsync(characterId, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false) is { } roundTableState)
            remainingEntries.AddRange(roundTableState.Entries.Select(entry => (entry.DungeonId, (int)entry.Remaining)));
        remainingEntries.AddRange(await battleship.RemainingAsync(characterId, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false));
        remainingEntries.AddRange((await threeKingdoms.ReadRemainingAsync(characterId, clock.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false)).Select(value => (value.DungeonId, (int)value.Remaining)));
        var partyQuota = await gothicParty.ReadQuotaAtAsync(characterId, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        remainingEntries.Add((partyQuota.DungeonId, partyQuota.Remaining));
        if (remainingEntries.Count > 0)
        {
            // A21 subtype1 and NOTI0227 write the same counter cache. Legacy dimensions
            // must never reset committed dungeon quotas when the full character view refreshes.
            var dimensions = publicState.Extras.Dimensions
                .Where(value => remainingEntries.All(current => current.DungeonId != value.Key)).ToList();
            var nextOrder = publicState.Extras.Dimensions.Count == 0 ? 0
                : checked(publicState.Extras.Dimensions.Max(value => value.SortOrder) + 1);
            foreach (var current in remainingEntries)
            {
                var previous = publicState.Extras.Dimensions.Where(value => value.Key == current.DungeonId)
                    .OrderBy(value => value.SortOrder).ToArray();
                dimensions.Add((previous.Length == 0 ? nextOrder++ : previous[0].SortOrder,
                    current.DungeonId, previous.FirstOrDefault().Value1, current.Remaining));
            }
            publicState = publicState with { Extras = publicState.Extras with { Dimensions = dimensions } };
        }
        var featureState = features.Build(storage.Features);
        var creatureStates = await stores.ReadAsync(creatureStore,
            pets => pets.ReadAllAsync(characterId, cancellationToken)).ConfigureAwait(false);
        featureState = featureState with
        {
            Pets = creatureStates.Select(CreatureRuntimeProjection.Build).ToArray()
        };
        return new CharacterEntryState(
            characterId,
            publicState,
            profile.Settings with
            {
                VisibilityBits = publicState.VisibilityBits,
                SeenNotices = await notices.GetSeenAsync(NoticeOwner.ForCharacter(characterId), NoticeGroup.Secondary, cancellationToken),
            },
            skillQuest.Skills,
            skillQuest.Quests,
            progression.Build(storage.Progression),
            featureState)
        {
            GuildMember = membership?.Member,
        };
    }
}
