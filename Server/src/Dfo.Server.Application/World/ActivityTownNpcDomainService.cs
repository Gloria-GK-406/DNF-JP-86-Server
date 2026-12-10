using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World.BossTower;
using Dfo.Server.Application.Events.Features.HotDeal;

namespace Dfo.Server.Application.World;

internal sealed record ActivityTownNpcOptions(bool MoroLaboratoryEnabled, bool RoundTableEnabled, bool DailyBossTowerEnabled,
    bool KronosEnabled, bool LuckyBalloonEnabled, bool HugePumpkinEnabled, bool GrowthSupportEnabled = false,
    bool GuessNumberEnabled = false, bool TerraRaceEnabled = false, bool SlotMachineEnabled = false, bool LuckyPickEnabled = false, bool FarmEnabled = false,
    bool BingoEnabled = false);

internal sealed class ActivityTownNpcDomainService(ActivityTownNpcOptions options,
    IEventManagementDomainService events, RoundTableDungeonRuleService roundTable, ICardGameDomainService cardGame,
    DailyBossTowerRuleService bossTower, GothicPartyRuleService gothicParty, KronosDungeonRuleService kronos,
    IEventPersistence configurations, CaptureAntonieRuleService captureAntonie, LuckyBalloonRuleService luckyBalloon,
    HugePumpkinRuleService pumpkin, GrowthSupportTownNpcRuleService growthSupport, TimeProvider clock,
    HotDealRuleService hotDeal, YundyRunRuleService yundy, YundyRunTownRuleService yundyTown,
    PhantomAnvilRuleService phantomAnvil,
    GuessNumberRuleService guessNumber,
    IMahjongDomainService mahjong, JewelryBattleTownNpcRuleService jewelryBattle,
    TerraRaceTownRuleService terraRaceTown, SlotMachineTownNpcRuleService slotMachine,
    AdventurerTrainingTownNpcRuleService adventurerTraining, LuckyPickTownNpcRuleService luckyPick,
    FishingTownNpcRuleService fishing, FarmTownNpcRuleService farm,
    BingoTownNpcRuleService bingo, TreasureCityExchange treasureCityExchange,
    ManagedEventTownNpcDomainService declared) : IActivityTownNpcDomainService
{
    public async ValueTask<IReadOnlyList<TownNpcDisplay>> ReadDisplaysAsync(byte townId, byte areaId,
        int? changedEventId, DateTimeOffset? at, CancellationToken ct)
    {
        var now = at ?? clock.GetUtcNow();
        List<TownNpcDisplay> displays = [];
        var monie = MoroLaboratoryRuleService.EntranceNpc;
        if (options.MoroLaboratoryEnabled && Matches<MoroLaboratoryEvent>(monie))
            displays.Add(new(monie, await events.IsOpenAsync<MoroLaboratoryEvent>(now, ct).ConfigureAwait(false)));
        var merlin = RoundTableDungeonRuleService.EntranceNpc;
        if (options.RoundTableEnabled && Matches<RoundTableEntranceEvent>(merlin)
            && await roundTable.CanPlaceEntranceNpcAsync(ct).ConfigureAwait(false))
            displays.Add(new(merlin, await events.IsOpenAsync<RoundTableEntranceEvent>(now, ct).ConfigureAwait(false)));
        var hermes = KronosDungeonRuleService.EntranceNpc;
        if (options.KronosEnabled && Matches<KronosEntranceEvent>(hermes)
            && await kronos.CanPlaceEntranceNpcAsync(ct).ConfigureAwait(false))
            displays.Add(new(hermes, await events.IsOpenAsync<KronosEntranceEvent>(now, ct).ConfigureAwait(false)));
        if (await cardGame.ReadNpcDisplayAsync(townId, areaId, changedEventId, now, ct).ConfigureAwait(false) is { } cardNpc)
            displays.Add(cardNpc);
        var crea = DailyBossTowerRuleService.EventNpc;
        if (options.DailyBossTowerEnabled && Matches<DailyBossTowerEvent>(crea)
            && await bossTower.CanPlaceEventNpcAsync(ct).ConfigureAwait(false))
            displays.Add(new(crea, await events.IsOpenAsync<DailyBossTowerEvent>(now, ct).ConfigureAwait(false)));
        var cat = GothicPartyRuleService.EntranceNpc;
        if (Matches<GothicPartyEntranceEvent>(cat) && await gothicParty.IsCandidateAvailableAsync(ct).ConfigureAwait(false))
            displays.Add(new(cat, await events.IsOpenAsync<GothicPartyEntranceEvent>(now, ct).ConfigureAwait(false)));
        if ((changedEventId is null || changedEventId == CaptureAntonieEvent.EventId)
            && await configurations.ConfigurationAsync(CaptureAntonieEvent.EventId, ct).ConfigureAwait(false) is not null
            && await captureAntonie.ResolveEggJarAsync(townId, areaId, ct).ConfigureAwait(false) is { } eggJar)
            displays.Add(new(eggJar, await events.IsOpenAsync<CaptureAntonieEvent>(now, ct).ConfigureAwait(false)));
        if (options.LuckyBalloonEnabled && (changedEventId is null || changedEventId == LuckyBalloonEvent.Definition.EventId)
            && await luckyBalloon.ReadEntranceNpcsAsync(townId, areaId, ct).ConfigureAwait(false) is { Count: > 0 } balloonNpcs)
        {
            var visible = await events.IsOpenAsync<LuckyBalloonEvent>(now, ct).ConfigureAwait(false);
            displays.AddRange(balloonNpcs.Select(npc => new TownNpcDisplay(npc, visible)));
        }
        if (options.HugePumpkinEnabled && pumpkin.IsPlaza(townId, areaId)
            && (changedEventId is null || changedEventId == HugePumpkinEvent.Definition.EventId))
        {
            var placements = await pumpkin.DynamicPlacementsAsync(ct).ConfigureAwait(false);
            var open = await events.IsOpenAsync<HugePumpkinEvent>(now, ct).ConfigureAwait(false);
            displays.AddRange(placements.Select(npc => new TownNpcDisplay(npc, open)));
        }
        var hotDealNpc = HotDealRuleService.EntranceNpc;
        if (hotDeal.Enabled && Matches<HotDealEvent>(hotDealNpc)
            && await hotDeal.CanPlaceEntranceNpcAsync(ct).ConfigureAwait(false))
            displays.Add(new(hotDealNpc, await events.IsOpenAsync<HotDealEvent>(now, ct).ConfigureAwait(false)));
        var guide = GrowthSupportEvent.Guide;
        if (options.GrowthSupportEnabled && Matches<GrowthSupportEvent>(guide)
            && await growthSupport.CanPlaceGuideAsync(ct).ConfigureAwait(false))
            displays.Add(new(guide, await events.IsOpenAsync<GrowthSupportEvent>(now, ct).ConfigureAwait(false)));
        if (yundy.Enabled && (changedEventId is null || changedEventId == YundyRunEvent.Definition.EventId)
            && await yundyTown.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } cecil)
            displays.Add(new(cecil, await events.IsOpenAsync<YundyRunEvent>(now, ct).ConfigureAwait(false)));
        var anvil = PhantomAnvilEvent.Entrance;
        if (Matches<PhantomAnvilEvent>(anvil) && await phantomAnvil.CanPlaceNpcAsync(ct).ConfigureAwait(false))
            displays.Add(new(anvil, await events.IsOpenAsync<PhantomAnvilEvent>(now, ct).ConfigureAwait(false)));
        if (options.GuessNumberEnabled && (changedEventId is null || changedEventId == GuessNumberEvent.Definition.EventId)
            && await guessNumber.ReadGuidePlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } robot)
            displays.Add(new(robot, await events.IsOpenAsync<GuessNumberEvent>(now, ct).ConfigureAwait(false)));
        if (await mahjong.ReadNpcDisplayAsync(townId, areaId, changedEventId, now, ct).ConfigureAwait(false) is { } table)
            displays.Add(table);
        var cashy = JewelryBattleTownNpcRuleService.Entrance;
        if (Matches<JewelryBattleEvent>(cashy) && await jewelryBattle.CanPlaceAsync(ct).ConfigureAwait(false))
            displays.Add(new(cashy, await events.IsOpenAsync<JewelryBattleEvent>(now, ct).ConfigureAwait(false)));
        if (options.TerraRaceEnabled && (changedEventId is null || changedEventId == TerraRaceEvent.Definition.EventId)
            && await terraRaceTown.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } dimensionGate)
            displays.Add(new(dimensionGate, await events.IsOpenAsync<TerraRaceEvent>(now, ct).ConfigureAwait(false)));
        if (options.SlotMachineEnabled && (changedEventId is null || changedEventId == SlotMachineEvent.Definition.EventId)
            && await slotMachine.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } machine)
            displays.Add(new(machine, await events.IsOpenAsync<SlotMachineEvent>(now, ct).ConfigureAwait(false)));
        if ((changedEventId is null || changedEventId == AdventurerTrainingEvent.Definition.EventId)
            && await configurations.ConfigurationAsync(AdventurerTrainingEvent.Definition.EventId, ct).ConfigureAwait(false) is not null
            && await adventurerTraining.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } house)
            displays.Add(new(house, await events.IsOpenAsync<AdventurerTrainingEvent>(now, ct).ConfigureAwait(false)));
        if (options.LuckyPickEnabled && (changedEventId is null || changedEventId == LuckyPickEvent.Definition.EventId)
            && await luckyPick.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } pickNpc)
            displays.Add(new(pickNpc, await events.IsOpenAsync<LuckyPickEvent>(now, ct).ConfigureAwait(false)));
        if ((changedEventId is null || changedEventId == FishingEvent.Definition.EventId)
            && await fishing.ReadPlacementsAsync(townId, areaId, ct).ConfigureAwait(false) is { Count: > 0 } fishingNpcs)
        {
            var open = await events.IsOpenAsync<FishingEvent>(now, ct).ConfigureAwait(false);
            displays.AddRange(fishingNpcs.Select(npc => new TownNpcDisplay(npc, open)));
        }
        if (options.FarmEnabled && (changedEventId is null || changedEventId == FarmEvent.Definition.EventId)
            && await farm.ReadGuideAsync(townId, areaId, ct).ConfigureAwait(false) is { } shepherd)
            displays.Add(new(shepherd, await events.IsOpenAsync<FarmEvent>(now, ct).ConfigureAwait(false)));
        if (options.BingoEnabled && (changedEventId is null || changedEventId == BingoEvent.Definition.EventId)
            && await bingo.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } bingoNpc)
            displays.Add(new(bingoNpc, await events.IsOpenAsync<BingoEvent>(now, ct).ConfigureAwait(false)));
        if ((changedEventId is null || changedEventId == TreasureCityEvent.Definition.EventId)
            && await treasureCityExchange.ReadDisplayAsync(townId, areaId, now, ct).ConfigureAwait(false) is { } exchange)
            displays.Add(exchange);
        displays.AddRange(await declared.ReadDisplaysAsync(townId, areaId, changedEventId, now, ct).ConfigureAwait(false));
        return displays;

        bool Matches<TEvent>(TownNpcPlacement npc) where TEvent : class, IManagedEventDeclaration =>
            townId == npc.TownId && areaId == npc.AreaId
            && (changedEventId is null || changedEventId == TEvent.Definition.EventId);
    }
}
