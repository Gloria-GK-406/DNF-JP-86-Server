using Dfo.Server.Abstractions.ExpertJobs;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Abstractions;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Creatures;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Channel;
using Dfo.Server.Infrastructure.Configuration;
using Dfo.Server.Infrastructure.Content;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Dfo.Server.Infrastructure;

public sealed class InfrastructureModule : IServerModule
{
    public string Name => "Infrastructure";

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.TryAddSingleton(new Dfo.Server.Abstractions.World.GiantDragonOptions
        {
            Enabled = bool.Parse(configuration["GiantDragon:Enabled"] ?? "true"),
            RestoredVariantsEnabled = bool.Parse(configuration["GiantDragon:RestoredVariantsEnabled"] ?? "false"),
        });

        services.TryAddSingleton<Dfo.Server.Abstractions.World.IAltarDungeonContentSource, PvfAltarDungeonContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IGuardianAltarContentSource, PvfGuardianAltarContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.ISaoTowerContentSource, PvfSaoTowerContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Pvp.IPvpGradeDefinitionSource, PvfPvpGradeDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Pvp.IPvpDailyMissionDefinitionSource, PvfPvpDailyMissionDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Pvp.IPvpColosseumRuleSource, PvfPvpColosseumRuleSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Pvp.IPvpMapDefinitionSource, PvfPvpMapDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.ISouthernDaleContentSource, PvfSouthernDaleContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.ITreasureCityContentSource, PvfTreasureCityContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IDarkElfRuinsContentSource, PvfDarkElfRuinsContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.ITauKingdomContentSource, PvfTauKingdomContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageProposalContentSource, PvfMarriageProposalContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageDungeonContentSource, PvfMarriageDungeonContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageCapsuleContentSource, PvfMarriageCapsuleContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Content.IMarriageHousingContentSource, PvfMarriageHousingContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Marriage.IMarriageCeremonyContentSource, PvfMarriageCeremonyContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IHerasContentSource, PvfHerasContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.ILostLandContentSource, PvfLostLandContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.ILostLandDropContentSource, PvfLostLandDropContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.ILostLandConsumableDefinitionSource, PvfLostLandConsumableDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Raids.IAntonRaidRewardContentSource, PvfAntonRaidRewardContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IDespairTowerContentSource, PvfDespairTowerContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.ITournamentDungeonContentSource, PvfTournamentDungeonContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Characters.IFatigueBurningDungeonContentSource, PvfFatigueBurningDungeonContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.Features.HotTime.IHotTimeNativeContentSource, PvfHotTimeNativeContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IDimensionDungeonContentSource, PvfDimensionDungeonContentSource>();
        services.TryAddSingleton<ITeleportConsumableDefinitionSource, PvfTeleportConsumableDefinitionSource>();
        services.TryAddSingleton<IServerConfigService>(_ => new ServerConfigService(configuration));
        services.TryAddSingleton<IChannelLoginDeploymentSource, ChannelLoginDeploymentSource>();
        if (bool.TryParse(configuration["LauncherAuth:Enabled"], out var launcherEnabled)
            && launcherEnabled)
        {
            services.TryAddSingleton<IPublicEndpointSource>(
                new ConfigurationPublicEndpointSource(
                    PublicEndpointConfiguration.FromConfiguration(configuration)));
        }
        var options = ChannelSourceOptions.FromConfiguration(configuration);
        services.TryAddSingleton(options);
        services.TryAddSingleton(new FileChannelScriptSource(options.ScriptVersion, options.ScriptPath));
        services.TryAddSingleton<IChannelScriptSource>(
            provider => provider.GetRequiredService<FileChannelScriptSource>());
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IHostedService, ChannelScriptStartupService>());
        services.TryAddSingleton<IChannelCatalog>(
            new ConfigurationChannelCatalog(options.Channels));
        // The same file, read a second way. It is sent to the client verbatim as a script and it
        // also declares which channel pays extra for which dungeons, which nothing read until now.
        services.TryAddSingleton<IChannelExperienceSource, ChannelScriptExperienceSource>();
        // Static game content. The archive opens lazily, so a server that never reads
        // content still starts when Script.pvf is absent.
        services.TryAddSingleton(new PvfContentOptions
        {
            ArchivePath = configuration["Pvf:ArchivePath"],
            ChunkCacheBytes = long.TryParse(configuration["Pvf:ChunkCacheBytes"], out var chunkCacheBytes)
                ? chunkCacheBytes
                : 0,
        });
        services.TryAddSingleton<PvfArchiveProvider>();
        services.TryAddSingleton<ICharacterMoodContentSource, PvfCharacterMoodContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Raids.IAntonRaidContentSource, PvfAntonRaidContentSource>();
        services.TryAddSingleton<IContentArchiveIdentity, PvfArchiveIdentity>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IGoldSilverHornContentSource, PvfGoldSilverHornContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildEconomySource, PvfGuildEconomySource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildRedPacketRuleSource, PvfGuildRedPacketRuleSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Guilds.IGuildDungeonContentSource, PvfGuildDungeonContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Inventory.IGuildCompoundContentSource, PvfGuildCompoundContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Achievements.IAchievementDefinitionSource, PvfAchievementDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Achievements.ITitleBookDefinitionSource, PvfTitleBookDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IHellDungeonDefinitionSource, PvfHellDungeonDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IHellRewardDefinitionSource, PvfHellRewardDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Inventory.IEpicBookDefinitionSource, PvfEpicBookDefinitionSource>();
        services.TryAddSingleton<IEpicPieceShopContentSource, PvfEpicPieceShopContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IBingoNativeDefinitionSource, PvfBingoNativeDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IWeeklyAttendanceDefinitionSource, PvfWeeklyAttendanceDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IWeeklyAttendanceDefinitionSource, PvfWeeklyAttendanceDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IPairPuzzleDefinitionSource, PvfPairPuzzleDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IFourDayChallengeDefinitionSource, PvfFourDayChallengeDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IMahjongDefinitionSource, PvfMahjongDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IPhoenixWeaponDefinitionSource, PvfPhoenixWeaponDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.ICardGameDefinitionSource, PvfCardGameDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IDailyAttendanceDefinitionSource, PvfDailyAttendanceDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IPcRoomTimePointDefinitionSource, PvfPcRoomTimePointDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IJoustDefinitionSource, PvfJoustDefinitionSource>();
        services.TryAddSingleton<IQuestDefinitionSource, PvfQuestDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.ICycleDungeonDefinitionSource, PvfCycleDungeonDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.IMirrorDungeonDefinitionSource, PvfMirrorDungeonDefinitionSource>();
        services.TryAddSingleton<IMailItemDefinitionSource, PvfMailItemDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Auction.IAuctionItemDefinitionSource, PvfAuctionItemDefinitionSource>();
        services.TryAddSingleton<IInventoryExpansionDefinitionSource, PvfInventoryExpansionDefinitionSource>();
        services.TryAddSingleton<ICargoItemDefinitionSource, PvfCargoItemDefinitionSource>();
        services.TryAddSingleton<ICargoTransportStoneDefinitionSource, PvfCargoTransportStoneDefinitionSource>();
        services.TryAddSingleton<IItemCatalogSource, PvfItemCatalogSource>();
        services.TryAddSingleton<IItemTooltipSource, PvfItemTooltipSource>();
        services.TryAddSingleton<IQuestParameterSource, PvfQuestParameterSource>();
        services.TryAddSingleton<IExperienceParameterSource, PvfExperienceParameterSource>();
        services.TryAddSingleton<IDungeonRankGradeSource, PvfDungeonRankGradeSource>();
        services.TryAddSingleton<IDungeonSecretShopContentSource, PvfDungeonSecretShopContentSource>();
        services.TryAddSingleton<IGoldCarryLimitSource, PvfGoldCarryLimitSource>();
        services.TryAddSingleton<ICharacterManageContentSource, PvfCharacterManageContentSource>();
        services.TryAddSingleton<IMercenaryExpeditionContentSource, PvfMercenaryExpeditionContentSource>();
        services.TryAddSingleton<ICollectionBoxDefinitionSource, PvfCollectionBoxDefinitionSource>();
        services.TryAddSingleton<ISkillRuleDefinitionSource, PvfSkillPointDefinitionSource>();
        services.TryAddSingleton<IAccountStrikerDefinitionSource, PvfAccountStrikerDefinitionSource>();
        services.TryAddSingleton<ICharacterStatDefinitionSource, PvfCharacterStatDefinitionSource>();
        services.TryAddSingleton<ICharacterSupportWeaponDefinitionSource, PvfCharacterSupportWeaponDefinitionSource>();
        services.TryAddSingleton<IKnightShieldDefinitionSource, PvfKnightShieldDefinitionSource>();
        services.TryAddSingleton<IDailyActivityDefinitionSource, PvfDailyActivityDefinitionSource>();
        services.TryAddSingleton<ILuckyPickProgressContentSource, PvfLuckyPickProgressContentSource>();
        services.TryAddSingleton<ICreatureDefinitionSource, PvfCreatureDefinitionSource>();
        services.TryAddSingleton<ICreatureRuleSource, PvfCreatureRuleSource>();
        services.TryAddSingleton<ICreatureEquipmentLifetimeSource, PvfCreatureEquipmentLifetimeSource>();
        services.TryAddSingleton<IEntryLifecycleContentSource, PvfEntryLifecycleContentSource>();
        services.TryAddSingleton<IInitialEquipmentDefinitionSource,
            PvfInitialEquipmentDefinitionSource>();
        services.TryAddSingleton<IDungeonRoomActorSource, PvfDungeonRoomActorSource>();
        services.TryAddSingleton<IIllusionTowerContentSource, PvfIllusionTowerContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.BossTower.IBossTowerContentSource, PvfBossTowerContentSource>();
        services.TryAddSingleton<PvfDungeonRoomDropSource>();
        services.TryAddSingleton<IDungeonRoomDropSource>(sp => sp.GetRequiredService<PvfDungeonRoomDropSource>());
        services.TryAddSingleton<IDungeonRoomObjectSource>(sp => sp.GetRequiredService<PvfDungeonRoomDropSource>());

        // One object behind both seams, because both read the same files and the rate table is
        // where two of the three gold sections live.
        services.TryAddSingleton<PvfDropRateTableSource>();
        services.TryAddSingleton<IDropRateTableSource>(
            provider => provider.GetRequiredService<PvfDropRateTableSource>());
        services.TryAddSingleton<IGoldDropTableSource>(
            provider => provider.GetRequiredService<PvfDropRateTableSource>());
        // Another file of that family, read by itself: its bands are named profiles rather than
        // parallel rates, so it gets its own reader rather than another path into the one above.
        services.TryAddSingleton<IClearRewardRateSource, PvfClearRewardRateSource>();
        services.TryAddSingleton<IDropItemPoolSource, PvfDropItemPoolSource>();
        services.TryAddSingleton<IIndependentDropTableSource, PvfIndependentDropTableSource>();
        services.TryAddSingleton<IExtraDropContentSource, PvfExtraDropContentSource>();
        services.TryAddSingleton<IWorldDropTableSource, PvfWorldDropTableSource>();
        services.TryAddSingleton<IMonsterDeclaredDropTableSource, PvfMonsterDeclaredDropTableSource>();
        services.TryAddSingleton<IEquipmentSlotDefinitionSource, PvfEquipmentSlotDefinitionSource>();
        services.TryAddSingleton<IDungeonExperienceProgressionPolicySource,
            PvfDungeonExperienceProgressionPolicySource>();
        services.TryAddSingleton<IEquipmentRequirementDefinitionSource, PvfEquipmentRequirementDefinitionSource>();
        services.TryAddSingleton<IAuraPartyTeleportContentSource, PvfAuraPartyTeleportContentSource>();
        services.TryAddSingleton<IInventorySortKeySource, PvfInventorySortKeySource>();
        services.TryAddSingleton<IPremiumServiceDefinitionSource, PvfPremiumServiceDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Rental.ILuckyStarRentalContentSource, PvfLuckyStarRentalContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IPhantomAnvilContentSource, PvfPhantomAnvilContentSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IFarmContentSource, PvfFarmContentSource>();
        services.TryAddSingleton<IQuestHelperPuppetDefinitionSource, PvfPremiumServiceDefinitionSource>();
        services.TryAddSingleton<IExpertSkillContractDefinitionSource,
            PvfExpertSkillContractDefinitionSource>();
        services.TryAddSingleton<ITownDefinitionSource, PvfTownDefinitionSource>();
        services.TryAddSingleton<PvfDungeonDefinitionSource>();
        services.TryAddSingleton<IDungeonDefinitionSource>(p => p.GetRequiredService<PvfDungeonDefinitionSource>());
        services.TryAddSingleton<IDungeonAdmissionDefinitionSource, PvfDungeonAdmissionDefinitionSource>();
        services.TryAddSingleton<IDungeonMapDefinitionSource, PvfDungeonMapDefinitionSource>();
        services.TryAddSingleton<IInitialSkillDefinitionSource, PvfInitialSkillDefinitionSource>();
        services.TryAddSingleton<ITutorialRewardDefinitionSource, PvfTutorialRewardDefinitionSource>();
        services.TryAddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>();
        services.TryAddSingleton<INpcShopDefinitionSource, PvfNpcShopDefinitionSource>();
        services.TryAddSingleton<ICraneMinigameDefinitionSource, PvfCraneMinigameDefinitionSource>();
        services.TryAddSingleton<INpcFavorDefinitionSource, PvfNpcFavorDefinitionSource>();
        services.TryAddSingleton<ICeraShopDefinitionSource, PvfCeraShopDefinitionSource>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Inventory.IVendingMachineDefinitionSource, PvfVendingMachineDefinitionSource>();
        services.TryAddSingleton<IRecipeContentSource, PvfRecipeContentSource>();
        services.TryAddSingleton<PvfPackageOpeningDefinitionSource>();
        services.TryAddSingleton<IPackageOpeningDefinitionSource>(provider => provider.GetRequiredService<PvfPackageOpeningDefinitionSource>());
        services.TryAddSingleton<ILotteryDefinitionCache>(provider => provider.GetRequiredService<PvfPackageOpeningDefinitionSource>());
        services.TryAddSingleton<IItemSaleDefinitionSource, PvfItemSaleDefinitionSource>();
        services.TryAddSingleton<IEquipmentRepairDefinitionSource, PvfEquipmentRepairDefinitionSource>();
        services.TryAddSingleton<IEquipmentDefinitionSource, PvfEquipmentDefinitionSource>();
        services.TryAddSingleton<IEquipmentEmancipateDefinitionSource, PvfEquipmentEmancipateDefinitionSource>();
        services.TryAddSingleton<IEquipmentGrowthDefinitionSource, PvfEquipmentGrowthDefinitionSource>();
        services.TryAddSingleton<PvfItemSocketDefinitionSource>();
        services.TryAddSingleton<IItemSocketDefinitionSource>(provider => provider.GetRequiredService<PvfItemSocketDefinitionSource>());
        services.TryAddSingleton<IEmblemDefinitionSource>(provider => provider.GetRequiredService<PvfItemSocketDefinitionSource>());
        services.TryAddSingleton<IEquipmentQualityDefinitionSource, PvfEquipmentQualityDefinitionSource>();
        services.TryAddSingleton<IEquipmentResealContentSource, PvfEquipmentResealContentSource>();
        services.TryAddSingleton<IAvatarCompoundDefinitionSource, PvfAvatarCompoundDefinitionSource>();
        services.TryAddSingleton<IAvatarConversionDefinitionSource, PvfAvatarConversionDefinitionSource>();
        services.TryAddSingleton<IAvatarDisjointDefinitionSource, PvfAvatarDisjointDefinitionSource>();
        services.TryAddSingleton<IAvatarAppearanceDefinitionSource, PvfAvatarAppearanceDefinitionSource>();
        services.TryAddSingleton<IAvatarTreatmentDefinitionSource, PvfAvatarTreatmentDefinitionSource>();
        services.TryAddSingleton<IEquipmentMagicSealGradeDefinitionSource, PvfEquipmentMagicSealGradeDefinitionSource>();
        services.TryAddSingleton<IEquipmentCompoundDefinitionSource, PvfEquipmentCompoundDefinitionSource>();
        services.TryAddSingleton<IEquipmentSynthesizerDefinitionSource, PvfEquipmentSynthesizerDefinitionSource>();
        services.TryAddSingleton<IEquipmentReinforcementDefinitionSource,
            PvfEquipmentReinforcementDefinitionSource>();
        services.TryAddSingleton<PvfEquipmentEnchantContentSource>();
        services.TryAddSingleton<IEquipmentEnchantContentSource>(sp => sp.GetRequiredService<PvfEquipmentEnchantContentSource>());
        services.TryAddSingleton<Dfo.Server.Abstractions.Inventory.IMonsterCardUpgradeDefinitionSource>(
            sp => sp.GetRequiredService<PvfEquipmentEnchantContentSource>());
        services.TryAddSingleton<Dfo.Server.Abstractions.Inventory.IMonsterCardCompoundDefinitionSource>(
            sp => sp.GetRequiredService<PvfEquipmentEnchantContentSource>());
        services.TryAddSingleton<IExpertJobDefinitionSource, PvfExpertJobDefinitionSource>();
        services.TryAddSingleton<IEquipmentMagicSealContentSource, PvfEquipmentMagicSealContentSource>();
        services.TryAddSingleton<IEquipmentOutworldContentSource, PvfEquipmentOutworldContentSource>();
        services.TryAddSingleton<IEquipmentForgingContentSource, PvfEquipmentForgingContentSource>();
        services.TryAddSingleton<IEquipmentDisjointDefinitionSource,
            PvfEquipmentDisjointDefinitionSource>();
        services.TryAddSingleton<IItemUseRuleDefinitionSource, PvfItemUseRuleDefinitionSource>();
        services.TryAddSingleton<IExperienceItemDefinitionSource, PvfExperienceItemDefinitionSource>();
        services.TryAddSingleton<IStackableActionDefinitionSource, PvfStackableActionDefinitionSource>();
        services.TryAddSingleton<IPaidCareerChangeContentSource, PvfPaidCareerChangeContentSource>();
        services.TryAddSingleton<IItemUsageRuleSource, PvfItemUsageRuleSource>();
        services.TryAddSingleton(ReadChannelEntryOptions(configuration));
        AddContentWarmups(services);
    }

    /// <summary>Content sources that load on first use and are warmed at startup (spec appendix B "启动预热").</summary>
    private static void AddContentWarmups(IServiceCollection services) => services
        .AddContentWarmup<IEquipmentGrowthDefinitionSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Auction.IAuctionItemDefinitionSource>()
        .AddContentWarmup<IEquipmentEmancipateDefinitionSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Achievements.IAchievementDefinitionSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Achievements.ITitleBookDefinitionSource>()
        .AddContentWarmup<IGoldCarryLimitSource>()
        .AddContentWarmup<ICharacterManageContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.World.IGoldSilverHornContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.World.IHellRewardDefinitionSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.World.ISaoTowerContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Pvp.IPvpGradeDefinitionSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Pvp.IPvpDailyMissionDefinitionSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Raids.IAntonRaidContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Raids.IAntonRaidRewardContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Inventory.IGuildCompoundContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Guilds.IGuildDungeonContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Guilds.IGuildEconomySource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Guilds.IGuildRedPacketRuleSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Pvp.IPvpColosseumRuleSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Pvp.IPvpMapDefinitionSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.World.IDarkElfRuinsContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Marriage.IMarriageCeremonyContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Marriage.IMarriageProposalContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Marriage.IMarriageCapsuleContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Content.IMarriageHousingContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.World.IDespairTowerContentSource>()
        .AddContentWarmup<ITownDefinitionSource>()
        .AddContentWarmup<IDailyActivityDefinitionSource>()
        .AddContentWarmup<ICollectionBoxDefinitionSource>()
        .AddContentWarmup<IQuestDefinitionSource>()
        .AddContentWarmup<IItemPlacementDefinitionSource>()
        .AddContentWarmup<IInitialEquipmentDefinitionSource>()
        .AddContentWarmup<IInitialSkillDefinitionSource>()
        .AddContentWarmup<IDungeonDefinitionSource>()
        .AddContentWarmup<IDungeonSecretShopContentSource>()
        .AddContentWarmup<IDungeonMapDefinitionSource>()
        .AddContentWarmup<IDungeonRoomDropSource>()
        .AddContentWarmup<IDungeonRoomActorSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.World.IAltarDungeonContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.World.IGuardianAltarContentSource>()
        // Whole indexes outside the synthetic load that executor jobs still reach.
        .AddContentWarmup<ICreatureDefinitionSource>()
        .AddContentWarmup<ICreatureEquipmentLifetimeSource>()
        .AddContentWarmup<ICreatureRuleSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.World.ICycleDungeonDefinitionSource>()
        .AddContentWarmup<IEquipmentResealContentSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.World.IMirrorDungeonDefinitionSource>()
        .AddContentWarmup<IQuestParameterSource>()
        .AddContentWarmup<IInventoryExpansionDefinitionSource>()
        .AddContentWarmup<IItemCatalogSource>()
        .AddContentWarmup<IEquipmentForgingContentSource>()
        .AddContentWarmup<IEquipmentOutworldContentSource>()
        .AddContentWarmup<IIllusionTowerContentSource>()
        .AddContentWarmup<IDropRateTableSource>()
        .AddContentWarmup<IClearRewardRateSource>()
        .AddContentWarmup<IAvatarCompoundDefinitionSource>()
        .AddContentWarmup<ICargoItemDefinitionSource>()
        .AddContentWarmup<ICeraShopDefinitionSource>()
        .AddContentWarmup<IEquipmentDisjointDefinitionSource>()
        .AddContentWarmup<IEquipmentEnchantContentSource>()
        .AddContentWarmup<IEquipmentMagicSealContentSource>()
        .AddContentWarmup<IEquipmentMagicSealGradeDefinitionSource>()
        .AddContentWarmup<IEquipmentQualityDefinitionSource>()
        .AddContentWarmup<IEquipmentReinforcementDefinitionSource>()
        .AddContentWarmup<IEquipmentRepairDefinitionSource>()
        .AddContentWarmup<IEquipmentRequirementDefinitionSource>()
        .AddContentWarmup<IExperienceItemDefinitionSource>()
        .AddContentWarmup<IInventorySortKeySource>()
        .AddContentWarmup<IItemSaleDefinitionSource>()
        .AddContentWarmup<IItemSocketDefinitionSource>()
        .AddContentWarmup<IItemUsageRuleSource>()
        .AddContentWarmup<IItemUseRuleDefinitionSource>()
        .AddContentWarmup<IMailItemDefinitionSource>()
        .AddContentWarmup<INpcShopDefinitionSource>()
        .AddContentWarmup<IRecipeContentSource>()
        .AddContentWarmup<IStackableActionDefinitionSource>()
        .AddContentWarmup<ITeleportConsumableDefinitionSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.World.ILostLandConsumableDefinitionSource>()
        .AddContentWarmup<ITutorialRewardDefinitionSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.Rental.ILuckyStarRentalContentSource>()
        .AddContentWarmup<IEquipmentSlotDefinitionSource>()
        .AddContentWarmup<ICharacterSupportWeaponDefinitionSource>()
        .AddContentWarmup<Dfo.Server.Abstractions.World.IHellDungeonDefinitionSource>();

    /// <summary>
    /// Which channels carry special entry rules. Defaults reproduce the legacy server, so
    /// a deployment that configures nothing behaves as it did before.
    /// </summary>
    private static ChannelEntryOptions ReadChannelEntryOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection("ChannelEntry");
        var defaults = ChannelEntryOptions.Legacy;

        return new ChannelEntryOptions(
            int.TryParse(section["SaintHornChannelId"], out var restrictedId)
                ? restrictedId
                : defaults.SaintHornChannelId,
            int.TryParse(section["SaintHornMinimumLevel"], out var minimumLevel)
                ? minimumLevel
                : defaults.SaintHornMinimumLevel,
            int.TryParse(section["FreeDuelChannelId"], out var freeDuelId)
                ? freeDuelId
                : defaults.FreeDuelChannelId,
            bool.TryParse(section["FreeDuelEnabled"], out var freeDuelEnabled)
                ? freeDuelEnabled
                : defaults.FreeDuelEnabled,
            int.TryParse(section["DefaultTownId"], out var defaultTownId)
                ? defaultTownId
                : defaults.DefaultTownId,
            int.TryParse(section["SaintHornTownId"], out var restrictedTownId)
                ? restrictedTownId
                : defaults.SaintHornTownId)
        {
            TotalMatchmakingChannelIds = section.GetSection("TotalMatchmakingChannelIds").GetChildren()
                .Select(entry => int.Parse(entry.Value ?? "", System.Globalization.CultureInfo.InvariantCulture))
                .ToArray(),
        };
    }
}

public sealed record ChannelSourceOptions(
    string ScriptVersion,
    string ScriptPath,
    string PublicServerIp,
    IReadOnlyList<ChannelServerInfo> Channels)
{
    public static ChannelSourceOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection("Channel");
        var scriptVersion = section["ScriptVersion"] ?? "66";
        var configuredPath = section["ScriptPath"] ?? "Resources/Channel/channel_info.etc";
        var scriptPath = Path.IsPathRooted(configuredPath)
            ? Path.GetFullPath(configuredPath)
            : Path.GetFullPath(configuredPath, AppContext.BaseDirectory);
        var publicServerIp = section["PublicServerIp"] ?? "127.0.0.1";

        var channels = section.GetSection("Channels")
            .GetChildren()
            .Select((channel, index) => ParseChannel(channel, index, publicServerIp))
            .ToArray();
        if (channels.Length == 0)
        {
            channels = configuration.GetSection("Networking:GamePorts")
                .GetChildren()
                .Select((port, index) => CreateDefaultChannel(index, ParsePort(port.Value)))
                .Select(channel => channel with { Host = publicServerIp })
                .ToArray();
        }

        if (channels.Length == 0)
        {
            channels = [new ChannelServerInfo(11, "#ch.11", 500, 0, publicServerIp, 10011)];
        }

        return new ChannelSourceOptions(scriptVersion, scriptPath, publicServerIp, channels);
    }

    private static ChannelServerInfo ParseChannel(
        IConfigurationSection section,
        int index,
        string defaultHost)
    {
        var id = int.TryParse(section["Id"], out var configuredId)
            ? configuredId
            : GetDefaultChannelId(index);
        var maximumUsers = int.TryParse(section["MaximumUsers"], out var configuredMaximum)
            ? configuredMaximum
            : 500;
        var currentUsers = int.TryParse(section["CurrentUsers"], out var configuredCurrent)
            ? configuredCurrent
            : 0;
        var port = ParsePort(section["Port"]);
        if (maximumUsers < 0 || currentUsers < 0)
        {
            throw new InvalidOperationException("Channel user counts cannot be negative.");
        }

        return new ChannelServerInfo(
            id,
            section["Name"] ?? $"#ch.{id}",
            maximumUsers,
            currentUsers,
            section["Host"] ?? defaultHost,
            port,
            byte.TryParse(section["LoginEnvironment"], out var environment) ? environment : null);
    }

    private static ChannelServerInfo CreateDefaultChannel(int index, int port)
    {
        var id = GetDefaultChannelId(index);
        return new ChannelServerInfo(id, $"#ch.{id}", 500, 0, "127.0.0.1", port);
    }

    private static int GetDefaultChannelId(int index) => index switch
    {
        0 => 11,
        1 => 100,
        2 => 68,
        _ => 101 + index,
    };

    private static int ParsePort(string? value)
    {
        if (!int.TryParse(value, out var port) || port is < 1 or > ushort.MaxValue)
        {
            throw new InvalidOperationException($"Channel port '{value}' is invalid.");
        }

        return port;
    }
}

internal sealed class FileChannelScriptSource(string version, string path) : IChannelScriptSource
{
    private readonly object _gate = new();
    private byte[]? _content;

    public string Version { get; } = version;

    public ValueTask<byte[]> ReadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureLoaded();
        lock (_gate)
        {
            return ValueTask.FromResult(_content!.ToArray());
        }
    }

    public void EnsureLoaded()
    {
        lock (_gate)
        {
            if (_content is not null) return;

            byte[] content;
            try
            {
                content = File.ReadAllBytes(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new InvalidOperationException(
                    $"Required channel script '{path}' could not be read.", exception);
            }

            if (content.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Required channel script '{path}' is empty.");
            }

            _content = content;
        }
    }
}

internal sealed class ChannelScriptStartupService(FileChannelScriptSource source) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        source.EnsureLoaded();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

internal sealed class ConfigurationChannelCatalog(IReadOnlyList<ChannelServerInfo> channels)
    : IChannelCatalog
{
    public ValueTask<IReadOnlyList<ChannelServerInfo>> GetChannelsAsync(
        CancellationToken cancellationToken) => ValueTask.FromResult(channels);
}
