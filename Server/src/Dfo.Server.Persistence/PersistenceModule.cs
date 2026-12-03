using Dfo.Server.Abstractions.ExpertJobs;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Persistence.Mail;
using Dfo.Server.Abstractions;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Authentication;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Creatures;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Persistence.Accounts;
using Dfo.Server.Persistence.Characters;
using Dfo.Server.Persistence.Creatures;
using Dfo.Server.Persistence.Database;
using Dfo.Server.Persistence.Inventory;
using Dfo.Server.Persistence.Quests;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Persistence;

/// <summary>
/// Puts the one database behind every contract that keeps something.
/// </summary>
/// <remarks>
/// Nothing outside this project names a type it registers: every class here is internal, and what
/// callers hold is the contract declared in Abstractions. That is the whole reason the project can
/// stand apart -- there is no surface for anyone to reach around the contract and touch a row.
///
/// It does not stand alone at runtime, though. Three of the registrations below ask for something
/// the content module provides, so a container built from this module by itself resolves nothing
/// useful. The two modules are meant to be present together, not chosen between.
/// </remarks>
public sealed class PersistenceModule : IServerModule
{
    public string Name => "Persistence";

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IEventPersistence, Dfo.Server.Persistence.Events.SqliteEventPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IPhoenixWeaponPersistence, Dfo.Server.Persistence.Events.SqlitePhoenixWeaponPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IPhantomAnvilProgress, Dfo.Server.Persistence.Events.SqlitePhantomAnvilProgress>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.ISlotMachinePersistence, Dfo.Server.Persistence.Events.SqliteSlotMachinePersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.ILuckyPickPersistence, Dfo.Server.Persistence.Events.SqliteLuckyPickPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IWeeklyAttendancePersistence, Dfo.Server.Persistence.Events.SqliteWeeklyAttendancePersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IFishingPersistence, Dfo.Server.Persistence.Events.SqliteFishingPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IRecommendedClearStore, Dfo.Server.Persistence.Events.SqliteRecommendedClearStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IPairPuzzlePersistence, Dfo.Server.Persistence.Events.SqlitePairPuzzlePersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IDiceBoardPersistence, Dfo.Server.Persistence.Events.SqliteDiceBoardPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IFourDayChallengePersistence, Dfo.Server.Persistence.Events.SqliteFourDayChallengePersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IBeanstalkPersistence, Dfo.Server.Persistence.Events.SqliteBeanstalkPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.ICardGamePersistence, Dfo.Server.Persistence.Events.SqliteCardGamePersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.ILuckyBalloonPersistence, Dfo.Server.Persistence.Events.SqliteLuckyBalloonPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IHugePumpkinPersistence, Dfo.Server.Persistence.Events.SqliteHugePumpkinPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.ISeriaDecorationPersistence, Dfo.Server.Persistence.Events.SqliteSeriaDecorationPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IGrowthSupportPersistence, Dfo.Server.Persistence.Events.SqliteGrowthSupportPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IGrowthEquipmentPersistence, Dfo.Server.Persistence.Events.SqliteGrowthEquipmentPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IDailyDungeonEntryLedger, Dfo.Server.Persistence.Events.SqliteDailyDungeonEntryLedger>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.ISnorkelingPersistence, Dfo.Server.Persistence.Events.SqliteSnorkelingPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IGuessNumberPersistence, Dfo.Server.Persistence.Events.SqliteGuessNumberPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IMahjongPersistence, Dfo.Server.Persistence.Events.SqliteMahjongPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IAdventurerTrainingPersistence, Dfo.Server.Persistence.Events.SqliteAdventurerTrainingPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IDailyAttendancePersistence, Dfo.Server.Persistence.Events.SqliteDailyAttendancePersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IPcRoomTimePointPersistence, Dfo.Server.Persistence.Events.SqlitePcRoomTimePointPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.Features.HotTime.IHotTimeProgressStore,
            Dfo.Server.Persistence.Events.Features.HotTime.SqliteHotTimeProgressStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IFatigueRewardPersistence, Dfo.Server.Persistence.Events.SqliteFatigueRewardPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IFarmPersistence, Dfo.Server.Persistence.Events.SqliteFarmPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IBingoNativePersistence, Dfo.Server.Persistence.Events.SqliteBingoNativePersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IBingoPersistence, Dfo.Server.Persistence.Events.SqliteBingoPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.ISeriaCommissionPersistence, Dfo.Server.Persistence.Events.SqliteSeriaCommissionPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IManagedEventActivationPersistence, Dfo.Server.Persistence.Events.SqliteManagedEventActivationPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.DomainEvents.IDomainEventPersistence,
            Dfo.Server.Persistence.DomainEvents.SqliteDomainEventPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IJoustPersistence, Dfo.Server.Persistence.Events.SqliteJoustPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IJewelryBattlePersistence, Dfo.Server.Persistence.Events.SqliteJewelryBattlePersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.ITerraRaceDomainStore, Dfo.Server.Persistence.Events.SqliteTerraRaceDomainStore>();
        var configuredDatabasePath = configuration["Database:Path"] ?? "Data/dfo-server.db";
        var databasePath = Path.IsPathRooted(configuredDatabasePath)
            ? configuredDatabasePath
            : Path.Combine(AppContext.BaseDirectory, configuredDatabasePath);
        // The database first: it is what every table below reaches through, and it is what
        // puts the file in shape.
        services.TryAddSingleton(provider => new SqliteDatabase(
            databasePath, provider.GetRequiredService<IDomainTransactionAccessor>()));
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageProposalDomainStore, Dfo.Server.Persistence.Marriage.SqliteMarriageProposalDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Characters.IMercenaryExpeditionDomainStore,
            Dfo.Server.Persistence.Characters.SqliteMercenaryExpeditionDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageQuestDomainStore, Dfo.Server.Persistence.Marriage.SqliteMarriageQuestDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageCeremonyDomainStore, Dfo.Server.Persistence.Marriage.SqliteMarriageCeremonyDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageChurchDomainStore, Dfo.Server.Persistence.Marriage.SqliteMarriageChurchDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageGuestbookDomainStore, Dfo.Server.Persistence.Marriage.SqliteMarriageGuestbookDomainStore>();
        services.TryAddSingleton<Dfo.Server.Persistence.Marriage.SqliteMarriageWeddingDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageWeddingDomainStore>(sp => sp.GetRequiredService<Dfo.Server.Persistence.Marriage.SqliteMarriageWeddingDomainStore>());
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageWeddingGuestDomainStore>(sp => sp.GetRequiredService<Dfo.Server.Persistence.Marriage.SqliteMarriageWeddingDomainStore>());
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageCapsuleDomainStore, Dfo.Server.Persistence.Marriage.SqliteMarriageCapsuleDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageHousingDomainStore, Dfo.Server.Persistence.Marriage.SqliteMarriageHousingDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageRelationDomainStore, Dfo.Server.Persistence.Marriage.SqliteMarriageRelationDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageDivorceDomainStore, Dfo.Server.Persistence.Marriage.SqliteMarriageDivorceDomainStore>();
        services.TryAddSingleton<IEpicBookDomainStore, SqliteEpicBookDomainStore>();
        services.TryAddSingleton<IMirrorAradQuestDomainStore, SqliteMirrorAradQuestDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.ISouthernDaleDomainStore, Dfo.Server.Persistence.Characters.SqliteSouthernDaleDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IDarkElfRuinsDomainStore, Dfo.Server.Persistence.Characters.SqliteDarkElfRuinsDomainStore>();
        services.TryAddSingleton<ICharacterNameTagDomainStore, SqliteCharacterNameTagDomainStore>();
        services.TryAddSingleton<ICharacterRenameDomainStore, SqliteCharacterRenameDomainStore>();
        services.TryAddSingleton<ICharacterIdentityRepository, SqliteCharacterIdentityRepository>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Relations.ICharacterRelationDomainStore, Dfo.Server.Persistence.Relations.SqliteCharacterRelationDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildPointAccount, Dfo.Server.Persistence.Guilds.SqliteGuildPointAccount>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildDomainStore, Dfo.Server.Persistence.Guilds.SqliteGuildDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildVolunteerStore, Dfo.Server.Persistence.Guilds.SqliteGuildVolunteerStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildAllianceStore, Dfo.Server.Persistence.Guilds.SqliteGuildAllianceStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildGiftStore, Dfo.Server.Persistence.Guilds.SqliteGuildGiftStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IHotDealPurchaseStore, Dfo.Server.Persistence.Events.SqliteHotDealPurchaseStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildRedPacketStore, Dfo.Server.Persistence.Guilds.SqliteGuildRedPacketStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildContributionStore, Dfo.Server.Persistence.Guilds.SqliteGuildContributionStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildDungeonStore, Dfo.Server.Persistence.Guilds.SqliteGuildDungeonStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildMonthlyContributionStore, Dfo.Server.Persistence.Guilds.SqliteGuildMonthlyContributionStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Auction.IAuctionDomainStore, Dfo.Server.Persistence.Auction.SqliteAuctionDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.PrivateStore.IPrivateStoreDomainStore, Dfo.Server.Persistence.PrivateStore.SqlitePrivateStoreDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.ISaoTowerDomainStore, Dfo.Server.Persistence.Characters.SqliteSaoTowerDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IDespairTowerDomainStore, Dfo.Server.Persistence.Characters.SqliteDespairTowerDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IGuardianAltarProgressDomainStore, Dfo.Server.Persistence.Characters.SqliteGuardianAltarProgressDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.UsageQuotas.IUsageQuotaStore, LegacyUsageQuotaStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Achievements.IAchievementPersistence, Dfo.Server.Persistence.Achievements.SqliteAchievementPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Achievements.ITitleBookPersistence, Dfo.Server.Persistence.Achievements.SqliteAchievementPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Raids.IAntonRaidRewardLedger, Dfo.Server.Persistence.Raids.SqliteAntonRaidRewardLedger>();
        services.TryAddSingleton<ICharacterExperienceStoragePolicy, Dfo.Server.Persistence.Schema.CharacterExperienceStoragePolicy>();
        services.TryAddSingleton<INoticeStateTable, Dfo.Server.Persistence.Notices.NoticeStateTable>();
        services.TryAddSingleton<IAccountTable>(
            provider => new SqliteAccountTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<IAccountPurchaseRestrictionTable, SqliteAccountPurchaseRestrictionTable>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Inventory.IDailyRefillSettingsPersistence, Dfo.Server.Persistence.Inventory.SqliteDailyRefillSettingsPersistence>();
        services.TryAddSingleton<IAuthenticationPersistence, SqliteAuthenticationPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Administration.IGmAdministrationPersistence, Dfo.Server.Persistence.Administration.SqliteGmAdministrationPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Administration.IGmPlayerDirectoryPersistence, Dfo.Server.Persistence.Administration.SqliteGmPlayerDirectoryPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Administration.IGmMailPersistence, Dfo.Server.Persistence.Administration.SqliteGmMailPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Initialization.IInitializationPersistence, Dfo.Server.Persistence.Initialization.SqliteInitializationPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Administration.IGmCeraPersistence, Dfo.Server.Persistence.Administration.SqliteGmCeraPersistence>();
        services.TryAddSingleton<Dfo.Server.Abstractions.PlayerPortal.IPlayerPortalPersistence, Dfo.Server.Persistence.PlayerPortal.SqlitePlayerPortalPersistence>();
        services.TryAddSingleton<IClientSettingsTable>(p => new SqliteClientSettingsTable(p.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<IAccountSettingsTable>(
            provider => new SqliteAccountSettingsTable(
                provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<IAccountPremiumTable>(
            provider => new SqliteAccountPremiumTable(
                provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<IAccountLotteryProgressTable>(
            provider => new SqliteAccountLotteryProgressTable(
                provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterTable>(
            provider => new SqliteCharacterTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterTutorialRepository>(provider => (ICharacterTutorialRepository)provider.GetRequiredService<ICharacterTable>());
        services.TryAddSingleton<ICharacterCareerChangeTable>(provider =>
            (ICharacterCareerChangeTable)provider.GetRequiredService<ICharacterTable>());
        services.TryAddSingleton<ICharacterSkillBuildTable, SqliteCharacterSkillBuildTable>();
        services.TryAddSingleton<ICharacterNpcFavorTable, SqliteCharacterNpcFavorTable>();
        services.TryAddSingleton<ICharacterSkillTable>(
            provider => new SqliteCharacterSkillTable(
                provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<IDungeonEffectOutboxTable>(
            provider => new SqliteDungeonEffectOutboxTable(
                provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterBuyRestrictTable>(
            provider => new SqliteCharacterBuyRestrictTable(
                provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterMercenarySupportTable>(
            provider => new SqliteCharacterMercenarySupportTable(
                provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterItemTable>(
            provider => new SqliteCharacterItemTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<IAccountCargoItemTable>(
            provider => new SqliteAccountCargoItemTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterContainerStateTable>(
            provider => new SqliteCharacterContainerStateTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<IInventoryExpansionStateTable, SqliteInventoryExpansionStateTable>();
        services.TryAddSingleton<IAccountCargoStateTable>(
            provider => new SqliteAccountCargoStateTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterConditionTable>(
            provider => new SqliteCharacterConditionTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterStatsTable>(
            provider => new SqliteCharacterStatsTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterPvpRecordTable>(
            provider => new SqliteCharacterPvpRecordTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterPvpSkillStateTable>(
            provider => new SqliteCharacterPvpSkillStateTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<Dfo.Server.Abstractions.Pvp.IPvpRecordDomainStore, Dfo.Server.Persistence.Pvp.SqlitePvpRecordDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Pvp.IPvpDailyMissionStore, Dfo.Server.Persistence.Pvp.SqlitePvpDailyMissionStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Pvp.IPvpColosseumStore, Dfo.Server.Persistence.Pvp.SqlitePvpColosseumStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Pvp.IPvpTotalMatchTeamDomainStore, Dfo.Server.Persistence.Pvp.SqlitePvpTotalMatchTeamDomainStore>();
        services.TryAddSingleton<ICharacterSettingsTable>(
            provider => new SqliteCharacterSettingsTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<IExpertJobStateStore>(provider => new SqliteExpertJobStateStore(
            provider.GetRequiredService<SqliteDatabase>(), provider.GetRequiredService<ICharacterExpertJobTable>(),
            provider.GetRequiredService<ICharacterExpertRecipeTable>()));
        services.TryAddSingleton<ICharacterExpertJobTable>(
            provider => new SqliteCharacterExpertJobTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterDailyChallengeTable>(
            provider => new SqliteCharacterDailyChallengeTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<IDailyChallengeStore>(
            provider => new SqliteDailyChallengeStore(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterCarriedGoldTable>(
            provider => new SqliteCharacterCarriedGoldTable(
                provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<INpcShopPurchaseTable, SqliteNpcShopPurchaseTable>();
        services.TryAddSingleton<ICharacterGoldLimitTable>(
            provider => new SqliteCharacterGoldLimitTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<IConsumableCooldownTable, SqliteConsumableCooldownTable>();
        services.TryAddSingleton<ITimedItemEffectTable, SqliteTimedItemEffectTable>();
        services.TryAddSingleton<IEquipmentUnlockDeadlineTable, SqliteEquipmentUnlockDeadlineTable>();
        services.TryAddSingleton<ICharacterItemEffectTable>(
            provider => new SqliteCharacterItemEffectTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterItemLockTable>(
            provider => new SqliteCharacterItemLockTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<Dfo.Server.Abstractions.Rental.ILuckyStarDomainStore, Dfo.Server.Persistence.Inventory.SqliteLuckyStarDomainStore>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Rental.IEquipmentRentalDomainStore, Dfo.Server.Persistence.Inventory.SqliteEquipmentRentalDomainStore>();
        services.TryAddSingleton<ICharacterRentalTable>(
            provider => new SqliteCharacterRentalTable(provider.GetRequiredService<SqliteDatabase>(), provider.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton<IPremiumServiceUsageTable, SqlitePremiumServiceUsageTable>();
        services.TryAddSingleton<IConsumableUsageTable, SqliteConsumableUsageTable>();
        services.TryAddSingleton<ICharacterFatigueTable, SqliteCharacterFatigueTable>();
        services.TryAddSingleton<ICharacterDailyCounterTable>(
            provider => new SqliteCharacterDailyCounterTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterEntryTable>(
            provider => new SqliteCharacterEntryTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterHotkeyTable>(
            provider => new SqliteCharacterHotkeyTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterDimensionTable>(
            provider => new SqliteCharacterDimensionTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterComboPageTable>(
            provider => new SqliteCharacterComboPageTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterShieldDeckTable>(
            provider => new SqliteCharacterShieldDeckTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterActiveQuestTable>(
            provider => new SqliteCharacterActiveQuestTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterQuestNotifyTable>(
            provider => new SqliteCharacterQuestNotifyTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterQuestClearFlagTable>(
            provider => new SqliteCharacterQuestClearFlagTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterGrowthWeaponTable>(
            provider => new SqliteCharacterGrowthWeaponTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterDailyChallengeEntryTable>(
            provider => new SqliteCharacterDailyChallengeEntryTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterDailyChallengeTailTable>(
            provider => new SqliteCharacterDailyChallengeTailTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterDailyScheduleTable>(
            provider => new SqliteCharacterDailyScheduleTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterDungeonPermissionTable>(
            provider => new SqliteCharacterDungeonPermissionTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterDailyCounterValueTable>(
            provider => new SqliteCharacterDailyCounterValueTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterCreatureTable>(
            provider => new SqliteCharacterCreatureTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterTitleBookTable>(
            provider => new SqliteCharacterTitleBookTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterAchievementTable>(
            provider => new SqliteCharacterAchievementTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICollectionBoxSelectionTable, SqliteCollectionBoxSelectionTable>();
        services.TryAddSingleton<ICharacterCollectionBoxTable>(
            provider => new SqliteCharacterCollectionBoxTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterExpertRecipeTable>(
            provider => new SqliteCharacterExpertRecipeTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<ICharacterPvpMissionTable>(
            provider => new SqliteCharacterPvpMissionTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<IMailboxRepository, SqliteMailboxRepository>();
        services.TryAddSingleton<IMailboxMessageTable>(
            provider => new SqliteMailboxMessageTable(provider.GetRequiredService<SqliteDatabase>()));
        services.TryAddSingleton<IMailboxAttachmentTable>(
            provider => new SqliteMailboxAttachmentTable(provider.GetRequiredService<SqliteDatabase>()));
        // The one store whose commit can still fail, and so the one a use case may hold. It is
        // registered as the item store without qualification because it is the one that keeps
        // things; the store that does not is asked for by its own name.
        services.TryAddSingleton(provider => new SqliteItemDomainStore(databasePath,
            provider.GetRequiredService<IInventoryContentsEventDomainService>()));
        services.TryAddSingleton<ITransientItemDomainStoreFactory, Dfo.Server.Persistence.Inventory.TransientItemDomainStoreFactory>();
        // The character's own rows, kept in the same database and therefore settled by the same
        // participant as the items it owns.
        services.TryAddSingleton<ICharacterDomainStore>(_ => new SqliteCharacterDomainStore(databasePath));
        services.TryAddSingleton<ICreatureDomainStore>(provider => new SqliteCreatureDomainStore(databasePath,
            provider.GetRequiredService<IInventoryContentsEventDomainService>()));
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildWarehouseCustodyStore>(
            provider => provider.GetRequiredService<SqliteItemDomainStore>());
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildWarehouseStore, Dfo.Server.Persistence.Guilds.SqliteGuildWarehouseStore>();
        services.TryAddSingleton<IItemDomainStore>(
            provider => provider.GetRequiredService<SqliteItemDomainStore>());
        // The character's quests, kept in the same database and therefore settled by the same
        // participant as the character and the items it owns.
        services.TryAddSingleton<IQuestDomainStore>(_ => new SqliteQuestDomainStore(databasePath));
        // The character's combo pages, kept in the same database and therefore settled by the same
        // participant again. It is handed the entry load's own reader of those rows rather than
        // being left to select them a second way.
        services.TryAddSingleton<IDarkKnightComboDomainStore>(
            provider => new SqliteDarkKnightComboDomainStore(
                databasePath, provider.GetRequiredService<ICharacterComboPageTable>()));
    }
}
