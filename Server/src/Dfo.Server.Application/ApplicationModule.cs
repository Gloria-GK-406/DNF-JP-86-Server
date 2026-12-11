using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Pvp;
using Dfo.Server.Application.ExpertJobs;
using Dfo.Server.Application.UsageQuotas;
using Dfo.Server.Application.Marriage;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Events.Features.HotTime;
using Dfo.Server.Application.Rental;
using Dfo.Server.Application.Administration;
using Dfo.Server.Application.PlayerPortal;
using Dfo.Server.Application.Initialization;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Application.Mail;
using Dfo.Server.Application.Relations;
using Dfo.Server.Application.Chat;
using Dfo.Server.Application.Configuration;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Authentication;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Authentication;
using Dfo.Server.Data.Authentication;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Effects;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Settlement;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World.IllusionTower;
using Dfo.Server.Abstractions;
using Dfo.Server.Application.Accounts;
using Dfo.Server.Application.Channel;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Creatures;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.HttpOperations;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Quests;
using Dfo.Server.Application.Settlement;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Application.Parties;
using Dfo.Server.Application.Raids;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Application.Users;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Channel;
using Dfo.Server.Application.Sessions.Lifecycle;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Dfo.Server.Abstractions.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application;

public sealed class ApplicationModule : IServerModule
{
    public string Name => "Application";

    /// <summary>Reads <c>Experience:PremiumRates</c> as premium type to added rate.</summary>
    /// <remarks>
    /// A malformed entry is skipped rather than failing startup: this is an operator's dial, and a
    /// server that will not boot because one rate was mistyped is worse than one that boots paying
    /// the rates it could read.
    /// </remarks>
    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);
        services.AddTaskScheduling();
        services.AddOnlineExpiredItemCleanup();
        services.AddCharacterNameTags();
        services.AddSingleton<Dfo.Server.Application.Characters.MercenaryExpeditionRuleService>();
        services.AddSingleton<Dfo.Server.Abstractions.Characters.IMercenaryExpeditionDomainService,
            Dfo.Server.Application.Characters.MercenaryExpeditionDomainService>();
        services.AddCharacters(configuration);
        services.AddEventDispatching();
        services.AddUsageQuotas();
        services.AddAltarDungeons(configuration);
        services.AddMarriage(configuration);
        services.AddInventory();
        services.AddCraneMinigame(configuration);
        services.AddMirrorAradQuests();
        services.AddDungeonContents(configuration);
        services.AddMapClearQuests();
        Dfo.Server.Application.Achievements.AchievementRegistration.AddAchievements(services);
        services.TryAddSingleton<Dfo.Server.Abstractions.Raids.IAntonRaidRewardGrantDomainService, Dfo.Server.Application.Raids.AntonRaidRewardGrantDomainService>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Raids.IAntonRaidRewardSettlementDomainService, Dfo.Server.Application.Raids.AntonRaidRewardSettlementDomainService>();
        services.AddDomainEvent<MailCreated>("mail.created", 1);
        services.AddMail();
        services.AddChat();
        Dfo.Server.Application.ServerBroadcast.ServerBroadcastRegistration.AddServerBroadcast(services);
        services.AddRelations();
        Dfo.Server.Application.Guilds.GuildRegistration.AddGuilds(services);
        Dfo.Server.Application.Auction.AuctionRegistration.AddAuction(services, configuration);
        Dfo.Server.Application.PrivateStore.PrivateStoreRegistration.AddPrivateStore(services);
        Dfo.Server.Application.Trade.PlayerTradeRegistration.AddPlayerTrade(services);
        services.AddEvents(configuration);
        Events.Features.HotDeal.HotDealRegistration.AddHotDeal(services, configuration);
        services.AddHotTime();
        services.AddJoust();
        services.AddSeriaDecoration();
        services.AddWeeklyAttendance();
        services.AddFishing(configuration);
        services.AddRecommendedClear(configuration);
        PairPuzzleEvent.Register(services);
        services.AddDiceBoard();
        services.AddFourDayChallenge();
        services.AddCardGame(configuration);
        services.AddLuckyBalloon();
        services.AddHugePumpkin(configuration);
        services.AddPhantomAnvil(configuration);
        services.AddGrowthSupport(configuration);
        PhoenixWeaponEvent.Register(services);
        GrowthEquipmentEvent.Register(services);
        services.TryAddSingleton<SnorkelingRuleService>();
        services.AddManagedEvent<SnorkelingEvent>();
        services.TryAddSingleton<ISnorkelingDomainService, SnorkelingDomainService>();
        services.AddSnorkelingShop();
        services.AddManagedEventClearProgress<SnorkelingEvent, SnorkelingClearSubscriber>();
        services.AddGuessNumber();
        services.AddMahjong();
        services.AddJewelryBattle(configuration);
        services.AddSlotMachine(configuration);
        services.AddAdventurerTraining(configuration);
        services.AddLuckyPick(configuration);
        services.AddDailyAttendance();
        services.AddPcRoomTimePoint();
        services.AddFatigueReward();
        services.AddFarm();
        services.AddBingo(configuration);
        services.AddSeriaCommission();
        Dfo.Server.Application.GameplayParameters.GameplayParametersRegistration.AddGameplayParameters(services);
        services.TryAddSingleton(new ChannelListenerOptions(
            configuration.GetSection("Networking:GamePorts")
                .GetChildren()
                .Select(port => int.TryParse(port.Value, out var value) ? value : 0)
                .ToArray(),
            AllowAdvertisedPortFallback:
                !bool.TryParse(configuration["LauncherAuth:Enabled"], out var launcherEnabled)
                || !launcherEnabled));
        services.TryAddSingleton<Dfo.Server.Abstractions.Benefits.IGameplayBenefitRegistry, Benefits.GameplayBenefitRegistry>();
        services.TryAddSingleton(typeof(Benefits.GameplayBenefitsQuery<>));
        services.AddExperience(configuration);
        services.AddUsers();
        services.AddQuests();
        services.TryAddSingleton<IQuestHelperGroundBonusDomainService, QuestHelperGroundBonusDomainService>();
        services.TryAddSingleton<IQuestCompletionSettlementDomainService, QuestCompletionSettlementService>();
        services.AddDungeonFlow();
        services.AddDungeonClearRewards(configuration);
        services.AddChannel();
        services.AddTowns();
        services.AddSingleton(new Dfo.Server.Application.World.PublicUpgradeOptions(
            configuration.GetValue("PublicUpgrade:Enabled", false),
            configuration.GetValue<byte>("PublicUpgrade:TownId", 2),
            configuration.GetValue<byte>("PublicUpgrade:AreaId", 2),
            configuration.GetValue("PublicUpgrade:MaxSpectators", 100),
            configuration.GetValue("PublicUpgrade:MaxGoldPerGift", 5_000_000),
            configuration.GetValue("PublicUpgrade:MaxCubesPerGift", 1000)));
        services.AddSingleton<Dfo.Server.Application.World.PublicUpgradeRuleService>();
        services.AddSingleton<Dfo.Server.Abstractions.World.IPublicUpgradeRoomDomainService, Dfo.Server.Application.World.PublicUpgradeRooms>();
        services.AddSessionDepartureParticipant<Dfo.Server.Application.World.PublicUpgradeDepartureParticipant>();
        services.AddIllusionTower();
        services.AddDungeonDrops(configuration);
        services.AddCreatures();
        services.AddAccounts();
        services.TryAddSingleton<Dfo.Server.Abstractions.Configuration.IDailyResetRuleService, DailyResetRuleService>();
        services.AddRental();
        services.AddDungeonRuns();
        services.TryAddSingleton(new EpicPieceShopOptions(configuration.GetValue<decimal?>("EpicPieceShop:AppearanceChancePercent")
            ?? EpicPieceShopOptions.DefaultAppearanceChancePercent));
        services.TryAddSingleton<EpicPieceShopRuleService>();
        services.TryAddSingleton<IEpicPieceShopDomainService, EpicPieceShopDomainService>();
        services.AddDomainEvent<ItemMirrorRemoved>("inventory.mirror-removed", 1);
        services.AddEffects();
        services.AddExpertJobs();
        services.TryAddSingleton<IQuestClearCouponSettlementDomainService, QuestClearCouponSettlementService>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Notices.INoticeStateDomainService, Dfo.Server.Application.Notices.NoticeStateDomainService>();
        services.AddDomainEvent<ClientAppearanceSettingsChanged>("settings.appearance-changed", 1);
        services.AddAdministration();
        services.AddPlayerPortal();
        services.AddInitialization();
        services.AddSingleton<IItemCatalogSelectionRuleService>(p => p.GetRequiredService<IDailyRefillConfigurationRuleService>());
        services.AddSessions();
        services.AddPvp(configuration);
        services.AddAuthentication(configuration);
        services.AddParties();
        services.AddActivities();
        services.TryAddSingleton<AntonRaidRuleService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<
            Dfo.Server.Abstractions.Events.IEventInfoEntryDomainService, AntonRaidEventInfoDomainService>());
        services.TryAddSingleton<AntonRaidRewardRuleService>();
        services.TryAddSingleton<AntonRaidDomainService>();
        services.TryAddSingleton<IAntonRaidDomainService>(provider => provider.GetRequiredService<AntonRaidDomainService>());
        services.AddSessionDepartureParticipant<Dfo.Server.Application.Raids.AntonRaidLeaseDepartureParticipant>();
        services.AddSingleton<IDungeonBossClearHook>(provider => provider.GetRequiredService<AntonRaidDomainService>());
        services.AddDomainEvent<AntonRaidCombatChanged>("raid.anton-combat", 1);
        services.AddDomainEvent<AntonRaidPhaseConcluded>("raid.anton-phase-concluded", 1);
        services.AddDomainSubscriber<DungeonParticipantLeft, AntonRaidDomainService>("raid.anton-departure",
            Dfo.Server.Abstractions.DomainEvents.DomainEventDeliveryPolicy.Reliable);
        services.AddCommandDispatching();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<Dfo.Server.Application.Commands.INetworkConnectionLifecycleHandler, LoginSessionConnectionObserver>());
        services.AddHttpOperationCommands();
        services.AddNetworkMessageDispatching();
        services.AddNotificationDispatching();
        AddContentWarmups(services);
    }

    /// <summary>Rules that load on first use and are warmed at startup (spec appendix B "启动预热").</summary>
    private static void AddContentWarmups(IServiceCollection services)
    {
        services.AddContentWarmup<IPremiumServiceRuleService>()
            .AddContentWarmup<IQuestHelperPuppetRuleService>()
            .AddContentWarmup<IExperienceRuleService>()
            .AddContentWarmup<Dfo.Server.Abstractions.Events.IJoustRuleService>()
            .AddContentWarmup<ITournamentDungeonRuleService>()
            .AddContentWarmup<IEpicBookRuleService>()
            .AddContentWarmup<EpicPieceShopRuleService>()
            .AddContentWarmup<IDropRuleService>()
            .AddContentWarmup<ILostLandDropRuleService>();
        services.AddSingleton<Dfo.Server.Abstractions.Content.IContentWarmup, CharacterSkillRuleWarmup>();
    }
}
