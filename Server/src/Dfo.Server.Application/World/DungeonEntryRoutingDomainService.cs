using System.Collections.Frozen;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

public sealed class DungeonEntryRoutingDomainService(
    ILostLandDungeonDomainService lostLand,
    IMoroLaboratoryEntryDomainService laboratory,
    IGuardianAltarDomainService guardian,
    IGiantDragonDomainService giantDragon,
    ICoupleDungeonDomainService couples,
    IRoundTableDungeonDomainService roundTable,
    IGoldSilverHornDomainService goldSilverHorn,
    ISealedTreasureDomainService sealedTreasure,
    ISouthernDaleDomainService southern,
    IHerasDungeonDomainService heras,
    ITauKingdomDomainService tau,
    IHalloweenTrainDomainService halloweenTrain,
    IAltarDungeonDomainService altars,
    ITournamentDungeonDomainService tournaments,
    ISaoTowerDomainService sao,
    IDespairTowerDomainService despair,
    IMirrorDungeonEntryDomainService mirrors,
    ICycleDungeonEntryDomainService cycles,
    IDungeonEntryDecisionDomainService decisions,
    IDimensionDungeonDomainService dimensions,
    IHellDungeonEntryDomainService hell, IDarkElfRuinsDomainService ruins,
    IAntonRaidDomainService raids, IGuildDungeonDomainService guildDungeons,
    IBeanstalkDungeonDomainService beanstalk, IBattleshipGraciaDomainService carrier,
    IThreeKingdomsDungeonDomainService threeKingdoms, IGothicPartyDungeonDomainService gothicParty, IKronosDungeonDomainService kronos,
    IYundyRunDomainService yundyRun,
    ITerraRaceDomainService terraRace,
    ITownAreaDomainService townAreas, IEpicRoadDomainService epicRoad,
    ITreasureCityDomainService treasureCity,
    IEnumerable<IDungeonEntryRoute> routes) : IDungeonEntryRoutingDomainService
{
    private readonly FrozenDictionary<int, IDungeonEntryRoute> routes = Index(routes);

    public DungeonEntryIntent? AuthorizeTownSelection(SelectedSessionIdentity session, int dungeonId,
        bool raidChannel, bool mirror, DungeonEntryIntent? selection)
    {
        if (raidChannel || mirror || !routes.TryGetValue(dungeonId, out var route))
            return selection;
        var standing = townAreas.Find(session.CharacterId) is { Session: var owner, Area: var area } && owner == session
            ? area : (TownAreaKey?)null;
        return route.AuthorizeTownSelection(standing, selection);
    }

    public ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext entry, CancellationToken ct) =>
        entry.DungeonId == IEpicRoadDomainService.DungeonId ? epicRoad.EnterAsync(entry, ct)
        : entry.IsRaidChannel || entry.Facts.Intent.Kind == DungeonEntryIntentKind.AntonRaid
            || raids.SupportsDungeon(entry.DungeonId)
            ? raids.EnterAsync(entry, ct)
        : threeKingdoms.Supports(entry.DungeonId) ? threeKingdoms.EnterAsync(entry, ct)
        : roundTable.Supports(entry.DungeonId) || RoundTableDungeonRuleService.IsEventGate(entry.Facts.Intent.SelectionOrigin)
            ? roundTable.EnterAsync(entry, ct)
        : BattleshipGraciaRuleService.Supports(entry.DungeonId) ? carrier.EnterAsync(entry, ct)
        : guildDungeons.Supports(entry.DungeonId) ? guildDungeons.EnterAsync(entry, ct)
        : entry.DungeonId == MoroLaboratory.DungeonId ? laboratory.EnterAsync(entry, ct)
        : beanstalk.Supports(entry.DungeonId) ? beanstalk.EnterAsync(entry, ct)
        : entry.DungeonId == GothicPartyRuleService.DungeonId ? gothicParty.EnterAsync(entry, ct)
        : kronos.Supports(entry.DungeonId) ? kronos.EnterAsync(entry, ct)
        : entry.DungeonId == YundyRun.DungeonId ? yundyRun.EnterAsync(entry, ct)
        : entry.DungeonId == ITerraRaceDomainService.DungeonId ? terraRace.EnterAsync(entry, ct)
        : routes.TryGetValue(entry.DungeonId, out var route) ? route.EnterAsync(entry, ct)
        : ruins.Supports(entry.DungeonId) ? ruins.EnterAsync(entry, ct)
        : lostLand.Supports(entry.DungeonId) ? lostLand.EnterAsync(entry, ct)
        : guardian.Supports(entry.DungeonId) ? guardian.EnterAsync(entry, ct)
        : giantDragon.Supports(entry.DungeonId) ? giantDragon.EnterAsync(entry, ct)
        : couples.Supports(entry.DungeonId) ? couples.EnterAsync(entry, ct)
        : goldSilverHorn.Supports(entry.DungeonId) ? goldSilverHorn.EnterAsync(entry, ct)
        : sealedTreasure.Supports(entry.DungeonId) ? sealedTreasure.EnterAsync(entry, ct)
        : treasureCity.Supports(entry.DungeonId) ? treasureCity.EnterAsync(entry, ct)
        : southern.Supports(entry.DungeonId) ? southern.EnterAsync(entry, ct)
        : heras.Supports(entry.DungeonId) ? heras.EnterAsync(entry, ct)
        : halloweenTrain.Supports(entry.DungeonId) ? halloweenTrain.EnterAsync(entry, ct)
        : tau.Supports(entry.DungeonId) ? tau.EnterAsync(entry, ct)
        : altars.Supports(entry.DungeonId) ? altars.EnterAsync(entry, ct)
        : tournaments.Supports(entry.DungeonId) ? tournaments.EnterAsync(entry, ct)
        : sao.Supports(entry.DungeonId) ? sao.EnterAsync(entry, ct)
        : despair.IsTower(entry.DungeonId) ? despair.EnterAsync(entry, ct)
        : entry.MirrorQuestId is not null ? mirrors.EnterAsync(entry, ct)
        : entry.Facts.Intent.Kind == DungeonEntryIntentKind.Cycle ? cycles.EnterAsync(entry, ct)
        : decisions.ResolveEntryKind(entry) switch
        {
            DungeonEntryKind.Normal => dimensions.EnterAsync(entry, ct),
            DungeonEntryKind.ManualHell => hell.EnterManualAsync(entry, ct),
            DungeonEntryKind.RandomHell => hell.EnterRandomAsync(entry, ct),
        };

    private static FrozenDictionary<int, IDungeonEntryRoute> Index(IEnumerable<IDungeonEntryRoute> routes)
    {
        var byDungeon = new Dictionary<int, IDungeonEntryRoute>();
        foreach (var route in routes)
            if (!byDungeon.TryAdd(route.DungeonId, route))
                throw new InvalidOperationException(
                    $"Dungeon {route.DungeonId} has two entry routes: {byDungeon[route.DungeonId].GetType().Name} and {route.GetType().Name}.");
        return byDungeon.ToFrozenDictionary();
    }
}
