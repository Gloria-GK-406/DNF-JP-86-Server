using Dfo.Server.Application.Events;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World.IllusionTower;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Application.World.BossTower;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Application.World;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.World;

/// <summary>What the World domain registers for DungeonContents; called once from <see cref="ApplicationModule"/>.</summary>
internal static class DungeonContentsRegistration
{
    internal static IServiceCollection AddDungeonContents(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddTerraRace(configuration);
        services.AddManagedEvent<SouthernDaleEntranceEvent>();
        services.AddManagedEvent<BattleshipGraciaEvent>();
        services.TryAddSingleton(new BattleshipGraciaRuleService(configuration));
        services.TryAddSingleton<IBattleshipGraciaDomainService, BattleshipGraciaDomainService>();
        services.AddSingleton<IDungeonBossClearHook>(sp => sp.GetRequiredService<IBattleshipGraciaDomainService>());
        services.AddManagedEvent<TauKingdomEntranceEvent>();
        services.AddManagedEvent<HalloweenTrainEvent>();
        services.TryAddSingleton(new HalloweenTrainOptions(configuration.GetValue("HalloweenTrain:MaxCandyCartBonus", 10)));
        services.TryAddSingleton<HalloweenTrainRuleService>();
        services.TryAddSingleton<IHalloweenTrainDomainService, HalloweenTrainDomainService>();
        services.AddManagedEvent<EpicRoadEvent>();
        services.TryAddSingleton(new EpicRoadLootOptions(configuration.GetValue("EpicRoad:EquipmentDrops", true)));
        services.TryAddSingleton<EpicRoadRuleService>();
        services.TryAddSingleton<IEpicRoadDomainService, EpicRoadDomainService>();
        services.TryAddSingleton<IEpicRoadAccessDomainService, EpicRoadAccessDomainService>();
        services.AddSingleton<INpcShopParticipant, EpicRoadShopParticipant>();
        services.AddManagedEvent<HerasEntranceEvent>();
        services.AddManagedEvent<MoroLaboratoryEvent>();
        var defenseSeconds = configuration.GetValue("MoroLaboratory:DefenseSeconds", 120);
        var rewardFragments = configuration.GetValue("MoroLaboratory:RewardFragments", 4);
        if (defenseSeconds is < 1 or > 600 || rewardFragments is < 1 or > 1_000)
            throw new InvalidDataException("Invalid Moro Laboratory defense duration or reward.");
        services.TryAddSingleton(new MoroLaboratoryOptions(defenseSeconds, rewardFragments));
        services.TryAddSingleton<MoroLaboratoryRuleService>();
        services.TryAddSingleton<IMoroLaboratoryEntryDomainService, MoroLaboratoryEntryDomainService>();
        services.TryAddSingleton(new ActivityTownNpcOptions(
            configuration.GetValue("MoroLaboratory:EnableTownNpc", false),
            configuration.GetValue("RoundTable:EnableTownNpc", false),
            configuration.GetValue("DailyBossTower:EnableTownNpc", false),
            configuration.GetValue("Kronos:EnableTownNpc", false),
            configuration.GetValue("LuckyBalloon:EnableTownNpc", false),
            configuration.GetValue("HugePumpkin:EnableTownNpc", false),
            configuration.GetValue("GrowthSupport:EnableTownNpc", false),
            configuration.GetValue("GuessNumber:EnableTownNpc", false),
            configuration.GetValue("TerraRace:EnableTownNpc", false),
            configuration.GetValue("SlotMachine:EnableTownNpc", false),
            configuration.GetValue("LuckyPick:EnableTownNpc", false),
            configuration.GetValue("SheepFarm:EnableTownNpc", false),
            configuration.GetValue("Bingo:EnableTownNpc", configuration.GetValue("Bingo:EnableNativeBoard", false))));
        services.TryAddSingleton<IActivityTownNpcDomainService, ActivityTownNpcDomainService>();
        var testCharacter = configuration.GetValue<int?>("MoroLaboratory:TestEntranceCharacterId") is > 0 and var testCharacterId
            ? new CharacterId(testCharacterId) : (CharacterId?)null;
        services.TryAddSingleton(new MoroLaboratoryTestEntranceOptions(testCharacter));
        services.TryAddSingleton<ISelectCharacterSpawnOverrideDomainService, MoroLaboratoryTestEntrance>();
        services.AddManagedEvent<SealedTreasureEntranceEvent>();
        services.AddManagedEvent<GoldSilverHornEntranceEvent>();
        services.AddManagedEvent<GothicPartyEntranceEvent>();
        services.TryAddSingleton(GothicPartyRuleService.ReadSettings(configuration));
        services.TryAddSingleton<GothicPartyRuleService>();
        services.TryAddSingleton<GothicPartyDungeonDomainService>();
        services.TryAddSingleton<IGothicPartyDungeonDomainService>(sp => sp.GetRequiredService<GothicPartyDungeonDomainService>());
        // A count query names no shop; it asks about the party merchant's own one.
        services.AddNpcShopParticipant<IGothicPartyDungeonDomainService>([GothicPartyRuleService.NpcId], [GothicPartyRuleService.ShopId],
            (party, visit, ct) => party.CanAccessShopAsync(visit.Session, visit.NpcId,
                visit.ShopId ?? GothicPartyRuleService.ShopId, visit.At, ct));
        services.AddSingleton<IDungeonBossClearHook>(sp => sp.GetRequiredService<GothicPartyDungeonDomainService>());
        services.AddManagedEvent<BossTowerEntranceEvent>();
        services.AddManagedEvent<DailyBossTowerEvent>();
        services.AddManagedEventClearProgress<DailyBossTowerEvent, DailyBossTowerClearSubscriber>();
        services.AddManagedEvent<SaoTowerEntranceEvent>();
        services.AddManagedEvent<FriendshipHellEvent>();
        services.AddManagedEvent<RoundTableEntranceEvent>();
        services.TryAddSingleton(new RoundTableQuestOptions(configuration.GetValue("RoundTable:EnableQuests", false)));
        services.TryAddSingleton<RoundTableQuestPolicy>();
        services.AddNpcShopParticipant<RoundTableQuestPolicy>([.. Dfo.Server.Data.World.RoundTableQuestIds.Summons.Select(quest => quest.NpcId).Distinct()], [],
            (policy, visit, ct) => policy.CanShopAsync(visit.Session, visit.NpcId, ct));
        services.TryAddSingleton(new RoundTableAdmissionOptions(configuration.GetValue("RoundTable:AllowSoloGuildRoute", false)));

        var roundTableRewards = new RoundTableRewardPolicy(
            configuration.GetValue("RoundTable:NormalSeals", 2),
            configuration.GetValue("RoundTable:GuildSeals", 4),
            configuration.GetValue("RoundTable:CamlannSeals", 6));
        if (roundTableRewards.NormalSeals < 1 || roundTableRewards.GuildSeals <= roundTableRewards.NormalSeals
            || roundTableRewards.CamlannSeals <= roundTableRewards.GuildSeals || roundTableRewards.CamlannSeals > 999)
            throw new InvalidOperationException("Round Table seals must increase from normal to guild to Camlann, within 1–999.");
        services.TryAddSingleton(roundTableRewards);
        services.TryAddSingleton<RoundTableDungeonRuleService>();
        services.TryAddSingleton<IRoundTableDungeonDomainService, RoundTableDungeonDomainService>();
        services.AddSingleton<IDungeonBossClearHook>(sp => sp.GetRequiredService<IRoundTableDungeonDomainService>());

        services.AddManagedEvent<BeanstalkEvent>();
        services.AddManagedEventClearProgress<BeanstalkEvent, BeanstalkClearSubscriber>();
        services.TryAddSingleton(new BeanstalkRewardPolicy(
            Math.Clamp(configuration.GetValue("Beanstalk:LeavesPerClear", 4), 1, 100),
            Math.Clamp(configuration.GetValue("Beanstalk:NormalEggs", 1), 1, 100),
            Math.Clamp(configuration.GetValue("Beanstalk:KronosEggs", 2), 1, 100)));
        services.TryAddSingleton<BeanstalkRuleService>();
        services.TryAddSingleton<BeanstalkDomainService>();
        services.TryAddSingleton<Dfo.Server.Abstractions.Events.IBeanstalkDomainService>(
            sp => sp.GetRequiredService<BeanstalkDomainService>());
        services.AddNpcShopParticipant<Dfo.Server.Abstractions.Events.IBeanstalkDomainService>([BeanstalkRuleService.NpcId], [],
            (beanstalk, visit, ct) => beanstalk.CanAccessShopAsync(visit.Session, visit.NpcId, ct));
        services.TryAddSingleton<BeanstalkDungeonDomainService>();
        services.TryAddSingleton<IBeanstalkDungeonDomainService>(sp => sp.GetRequiredService<BeanstalkDungeonDomainService>());
        services.AddSingleton<IDungeonBossClearHook>(sp => sp.GetRequiredService<BeanstalkDungeonDomainService>());
        services.AddManagedEvent<KronosEntranceEvent>();
        var kronosNormalReward = configuration.GetValue("Kronos:NormalClearFragments", 3);
        var kronosGuildReward = configuration.GetValue("Kronos:GuildClearFragments", 6);
        services.TryAddSingleton(sp => new KronosDungeonRuleService(
            sp.GetRequiredService<ITownDefinitionSource>(), sp.GetRequiredService<IItemPlacementRuleService>(),
            kronosNormalReward, kronosGuildReward));
        services.TryAddSingleton<IKronosDungeonDomainService, KronosDungeonDomainService>();
        services.AddSingleton<IDungeonBossClearHook>(sp => sp.GetRequiredService<IKronosDungeonDomainService>());
        services.TryAddSingleton<IKronosTicketRefillDomainService, KronosTicketRefillDomainService>();
        services.AddSingleton<IOnlineRefilledTicketRule, KronosGuildTicketRule>();
        services.AddOnlineTicketRefill<IKronosTicketRefillDomainService, KronosDungeonRuleService>(
            "kronos.ticket-refill.online", 3, "RefillOnlineKronosTickets");
        services.AddDomainEvent<KronosTicketsRefilled>("kronos.tickets-refilled", 1);

        services.AddManagedEvent<ThreeKingdomsEntranceEvent>();

        var normalCrests = configuration.GetValue("ThreeKingdoms:NormalCrests", 2);
        var guildCrests = configuration.GetValue("ThreeKingdoms:GuildCrests", 4);
        if (normalCrests is < 1 or > 999 || guildCrests <= normalCrests || guildCrests > 999)
            throw new InvalidDataException("Three Kingdoms crest counts must be 1–999, with a higher guild reward.");
        services.TryAddSingleton(new ThreeKingdomsRewardPolicy(normalCrests, guildCrests));
        services.TryAddSingleton<ThreeKingdomsDungeonRuleService>();
        services.TryAddSingleton<IThreeKingdomsDungeonDomainService, ThreeKingdomsDungeonDomainService>();
        services.AddNpcShopParticipant<IThreeKingdomsDungeonDomainService>([ThreeKingdomsDungeonRuleService.EntranceNpc, ThreeKingdomsDungeonRuleService.CampNpc], [],
            (kingdoms, visit, ct) => kingdoms.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddSingleton<IDungeonBossClearHook>(sp => sp.GetRequiredService<IThreeKingdomsDungeonDomainService>());

        var dailyBossTowerFragments = DailyBossTowerRuleService.ReadClearFragments(configuration);
        services.TryAddSingleton(sp => new DailyBossTowerRuleService(sp.GetRequiredService<IDungeonDefinitionSource>(),
            sp.GetRequiredService<IBossTowerRuleService>(), sp.GetRequiredService<ITownDefinitionSource>(), dailyBossTowerFragments));
        services.TryAddSingleton<IDailyBossTowerDomainService, DailyBossTowerDomainService>();

        services.TryAddSingleton(CaptureAntonieOptions.Read(configuration));
        services.AddManagedEvent<CaptureAntonieEvent>();
        services.TryAddSingleton<CaptureAntonieRuleService>();
        services.TryAddSingleton<ICaptureAntonieDomainService, CaptureAntonieDomainService>();
        services.AddNpcShopParticipant<ICaptureAntonieDomainService>([CaptureAntonieRuleService.EggJarNpcId], [],
            (capture, visit, ct) => capture.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));

        services.TryAddSingleton<CoupleDungeonRule>();
        services.TryAddSingleton<ICoupleDungeonDomainService, CoupleDungeonDomainService>();
        services.TryAddSingleton<IHerasRuleService, HerasRuleService>();
        services.TryAddSingleton(sp => new HerasTrialRuleService(configuration.GetValue<bool>("HerasTrial:Enabled"),
            configuration.GetValue("HerasTrial:MidBossPercent", 25),
            sp.GetRequiredService<Dfo.Server.Abstractions.Content.IDungeonRoomActorSource>(),
            sp.GetRequiredService<Dfo.Server.Abstractions.Content.IDungeonRoomObjectSource>()));
        services.TryAddSingleton(new LostLandRuntimePolicy(configuration.GetValue<int?>("LostLand:LimitSecondsOverride"),
            configuration.GetValue<bool>("LostLand:UnlimitedEntriesForTesting")));
        services.TryAddSingleton<ILostLandRuleService, LostLandRuleService>();
        services.TryAddSingleton<ILostLandFeverRuleService, LostLandFeverRuleService>();
        services.TryAddSingleton<ILostLandDropRuleService, LostLandDropRuleService>();
        services.TryAddSingleton<ILostLandDungeonDomainService, LostLandDungeonDomainService>();
        services.TryAddSingleton<ILostLandConsumableRuleService, LostLandConsumableRuleService>();
        services.TryAddSingleton<ILostLandConsumableDomainService, LostLandConsumableDomainService>();
        var yundy = configuration.GetSection("YundyRun");
        services.AddManagedEvent<YundyRunEvent>();
        services.TryAddSingleton(new YundyRunOptions(yundy.GetValue<bool>("Enabled"),
            yundy.GetValue("DailyEntries", 3), yundy.GetValue("LimitSeconds", 60),
            yundy.GetValue("MaxPickups", 240), yundy.GetValue("FinishBonus", 50), yundy.GetValue<bool>("GrantRewards")));
        services.TryAddSingleton<YundyRunRuleService>();
        services.TryAddSingleton<IYundyRunDomainService, YundyRunDomainService>();
        services.TryAddSingleton<YundyRunTownRuleService>();
        services.TryAddSingleton<YundyRunShopAccessDomainService>();
        services.AddNpcShopParticipant<YundyRunShopAccessDomainService>([YundyRun.ShopNpcId], [],
            (yundy, visit, ct) => yundy.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        if (yundy.GetValue<bool>("Enabled"))
        {
            services.AddScoped<DailyDungeonEntryRefresh<YundyRunEvent>>();
            services.AddScheduledTaskFactory(sp => new("yundy-run.daily-refresh",
                new DailyResetTaskSchedule(sp.GetRequiredService<IDailyResetRuleService>()), typeof(DailyDungeonEntryRefresh<YundyRunEvent>)));
        }
        services.TryAddSingleton<IHerasDungeonDomainService, HerasDungeonDomainService>();
        services.TryAddSingleton<IHerasQuotaDomainService, HerasQuotaDomainService>();
        services.TryAddSingleton<IGiantDragonRuleService, GiantDragonRuleService>();
        services.TryAddSingleton<IGiantDragonDomainService, GiantDragonDomainService>();
        services.TryAddSingleton<ISouthernDaleRuleService, SouthernDaleRuleService>();
        services.TryAddSingleton(new DarkElfRuinsOptions(configuration.GetValue("DarkElfRuins:GuardianAppearancePercent",
            DarkElfRuinsOptions.DefaultGuardianAppearancePercent)));
        services.TryAddSingleton<IDarkElfRuinsRuleService, DarkElfRuinsRuleService>();
        services.TryAddSingleton<IDarkElfRuinsDomainService, DarkElfRuinsDomainService>();
        services.AddSingleton<IDungeonBossClearHook>(sp => sp.GetRequiredService<IDarkElfRuinsDomainService>());
        services.AddDomainEvent<DarkElfRuinsInventoryChanged>("darkelf-ruins.inventory-changed", 1);
        services.TryAddSingleton<ISealedTreasureRuleService, SealedTreasureRuleService>();
        services.TryAddSingleton<IGoldSilverHornRuleService, GoldSilverHornRuleService>();
        services.TryAddSingleton<IBossTowerRuleService, BossTowerRuleService>();
        services.TryAddSingleton<IBossTowerTicketDomainService, BossTowerTicketDomainService>();
        services.AddDomainEvent<BossTowerTicketRefilled>("boss-tower.ticket-refilled", 1);
        services.AddDomainEvent<DailyBossTowerTicketProgressChanged>("daily-boss-tower.ticket-progress-changed", 1);
        services.AddOnlineTicketRefill<IBossTowerTicketDomainService, IBossTowerRuleService>("boss-tower.ticket-refill.online", 2, "RefillOnlineBossTowerTicket");
        services.TryAddSingleton<IGoldSilverHornDomainService, GoldSilverHornDomainService>();
        var treasureCity = new TreasureCityOptions(configuration.GetValue("TreasureCity:Enabled", true),
            configuration.GetValue("TreasureCity:DailyEntries", 4),
            configuration.GetSection("TreasureCity:TicketMilestones").Get<int[]>() ?? [3, 6, 9]);
        if (treasureCity.DailyEntries is < 1 or > 100
            || treasureCity.TicketMilestones.Any(value => value is < 1 or > 1000)
            || !treasureCity.TicketMilestones.SequenceEqual(treasureCity.TicketMilestones.Distinct().Order()))
            throw new InvalidDataException("Treasure City requires a positive daily cap and ascending unique ticket milestones.");
        services.TryAddSingleton(treasureCity);
        services.TryAddSingleton<TreasureCityRuleService>();
        services.TryAddSingleton<ITreasureCityDomainService, TreasureCityDomainService>();
        services.AddSingleton<IDungeonBossClearHook>(sp => sp.GetRequiredService<ITreasureCityDomainService>());
        services.TryAddSingleton<TreasureCityExchange>();
        services.AddNpcShopParticipant<TreasureCityExchange>([TreasureCityRuleService.ExchangeNpcId], [TreasureCityRuleService.ExchangeShopId],
            (exchange, visit, ct) => exchange.CanAccessShopAsync(visit.Session, visit.NpcId, visit.ShopId, visit.At, ct));
        services.AddManagedEvent<TreasureCityEvent>();
        services.TryAddSingleton<ISealedTreasureDomainService, SealedTreasureDomainService>();
        services.TryAddSingleton<ISouthernDaleDomainService, SouthernDaleDomainService>();
        services.AddSingleton<IDungeonBossClearHook>(sp => sp.GetRequiredService<ISouthernDaleDomainService>());
        services.TryAddSingleton<ISouthernDaleQuestDomainService, SouthernDaleQuestDomainService>();
        services.AddDomainEvent<SouthernDaleInventoryChanged>("southern-dale.inventory-changed", 1);
        services.AddDomainEvent<SouthernDaleDailyRefillCompleted>("southern-dale.daily-refill-completed", 1);
        services.AddOnlineTicketRefill<ISouthernDaleDomainService, ISouthernDaleRuleService>("southern-dale.ticket-refill.online", 1, "RefillOnlineSouthernTicket");
        services.TryAddSingleton<ITauKingdomRuleService, TauKingdomRuleService>();
        services.TryAddSingleton<ITauKingdomDomainService, TauKingdomDomainService>();
        services.AddDomainEvent<TauKingdomTicketRefilled>("tau-kingdom.ticket-refilled", 1);
        services.AddOnlineTicketRefill<ITauKingdomDomainService, ITauKingdomRuleService>("tau-kingdom.ticket-refill.online", 0, "RefillOnlineTauTicket");
        services.TryAddSingleton<ISaoTowerRuleService, SaoTowerRuleService>();
        services.TryAddSingleton<ISaoTowerDomainService, SaoTowerDomainService>();
        services.AddSingleton<IDungeonBossClearHook>(sp => sp.GetRequiredService<ISaoTowerDomainService>());
        services.AddDomainEvent<SaoTowerCleared>("sao-tower.cleared", 1);
        services.TryAddSingleton<IDespairTowerRuleService, DespairTowerRuleService>();
        services.TryAddSingleton<IDespairTowerDomainService, DespairTowerDomainService>();
        services.TryAddSingleton<IDimensionDungeonRuleService, DimensionDungeonRuleService>();
        services.TryAddSingleton<IDimensionDungeonDomainService, DimensionDungeonDomainService>();
        services.TryAddSingleton<IHellDungeonEntryRuleService, HellDungeonEntryRuleService>();
        services.TryAddSingleton<IHellDungeonEntryDomainService, HellDungeonEntryDomainService>();
        services.TryAddSingleton<IMirrorDungeonRuleService, MirrorDungeonRuleService>();
        services.TryAddSingleton<IMirrorDungeonEntryDomainService, MirrorDungeonEntryDomainService>();
        services.TryAddSingleton<ITournamentDungeonRuleService, TournamentDungeonRuleService>();
        services.TryAddSingleton<TournamentDungeonDomainService>();
        services.TryAddSingleton<ITournamentDungeonDomainService>(sp => sp.GetRequiredService<TournamentDungeonDomainService>());
        services.AddDomainSubscriber<DungeonParticipantLeft, TournamentDungeonDomainService>("tournament.departure", Dfo.Server.Abstractions.DomainEvents.DomainEventDeliveryPolicy.Reliable);
        services.TryAddSingleton<ICycleDungeonRuleService, CycleDungeonRuleService>();
        services.TryAddSingleton<ICycleDungeonEntryDomainService, CycleDungeonEntryDomainService>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.BossTower.IBossTowerRewardRuleService, Dfo.Server.Application.World.BossTower.BossTowerRewardRuleService>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.BossTower.IBossTowerRewardDomainService, Dfo.Server.Application.World.BossTower.BossTowerRewardDomainService>();
        services.TryAddSingleton<Dfo.Server.Abstractions.World.BossTower.IBossTowerDomainService, Dfo.Server.Application.World.BossTower.BossTowerDomainService>();
        services.AddSessionDepartureParticipant<Dfo.Server.Application.World.BossTower.BossTowerDepartureParticipant>();
        services.TryAddSingleton<Dfo.Server.Application.World.IllusionTower.TowerInventoryDomainService>();
        return services;
    }
}
