using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed record ActivityTownNpcOptions(bool LuckyBalloonEnabled, bool HugePumpkinEnabled,
    bool GuessNumberEnabled = false, bool TerraRaceEnabled = false, bool SlotMachineEnabled = false, bool LuckyPickEnabled = false, bool FarmEnabled = false,
    bool BingoEnabled = false);

internal sealed class ActivityTownNpcDomainService(ActivityTownNpcOptions options,
    IEventManagementDomainService events, ICardGameDomainService cardGame,
    IEventPersistence configurations, CaptureAntonieRuleService captureAntonie, LuckyBalloonRuleService luckyBalloon,
    HugePumpkinRuleService pumpkin, TimeProvider clock,
    YundyRunRuleService yundy, YundyRunTownRuleService yundyTown,
    GuessNumberRuleService guessNumber,
    IMahjongDomainService mahjong,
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
        if (await cardGame.ReadNpcDisplayAsync(townId, areaId, changedEventId, now, ct).ConfigureAwait(false) is { } cardNpc)
            displays.Add(cardNpc);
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
        if (yundy.Enabled && (changedEventId is null || changedEventId == YundyRunEvent.Definition.EventId)
            && await yundyTown.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } cecil)
            displays.Add(new(cecil, await events.IsOpenAsync<YundyRunEvent>(now, ct).ConfigureAwait(false)));
        if (options.GuessNumberEnabled && (changedEventId is null || changedEventId == GuessNumberEvent.Definition.EventId)
            && await guessNumber.ReadGuidePlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } robot)
            displays.Add(new(robot, await events.IsOpenAsync<GuessNumberEvent>(now, ct).ConfigureAwait(false)));
        if (await mahjong.ReadNpcDisplayAsync(townId, areaId, changedEventId, now, ct).ConfigureAwait(false) is { } table)
            displays.Add(table);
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
    }
}
