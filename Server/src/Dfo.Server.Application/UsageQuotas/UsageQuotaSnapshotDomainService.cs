using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.UsageQuotas;

internal sealed class UsageQuotaSnapshotDomainService(IUsageQuotaDomainService quotas,
    IItemUsageDomainService items, IPremiumServiceDomainService premiums,
    IPremiumServiceUsageDomainService premiumUsage, TimeProvider clock, IDimensionDungeonDomainService dimensions,
    ILostLandDungeonDomainService lostLand, IMoroLaboratoryEntryDomainService moroLaboratory, IRoundTableDungeonDomainService roundTable,
    IBattleshipGraciaDomainService battleship,
    IThreeKingdomsDungeonDomainService threeKingdoms,
    IGothicPartyDungeonDomainService gothicParty,
    IDespairTowerDomainService despair, IDailyResetRuleService daily, IHerasQuotaDomainService heras, IAltarDungeonDomainService altars, ITournamentDungeonDomainService tournaments, IGoldSilverHornDomainService goldSilverHorn, IReviveCoinDomainService reviveCoins, IEpicRoadAccessDomainService epicRoad) : IUsageQuotaSnapshotDomainService
{
    public async ValueTask<UsageQuotaSnapshot> ReadAsync(AccountId accountId, CharacterId characterId,
        UsageQuotaFamily family, CancellationToken cancellationToken)
    {
        var at = clock.GetUtcNow();
        return family switch
        {
            // Quest list/completion projections already publish this claim's visible effects.
            UsageQuotaFamily.GiantDragonCrystalExchange or UsageQuotaFamily.AncientGate or UsageQuotaFamily.DailyBossTower or UsageQuotaFamily.TreasureCity => new(at, [], null, [], null),
            UsageQuotaFamily.MoroLaboratory => new(at, [], null, [], null, MoroLaboratoryRemaining:
                await moroLaboratory.ReadRemainingEntriesAtAsync(characterId, at, cancellationToken).ConfigureAwait(false)),
            UsageQuotaFamily.RoundTable => new(at, [], null, [], null, RoundTable:
                await roundTable.ReadStateAsync(characterId, at, cancellationToken).ConfigureAwait(false)),
            UsageQuotaFamily.BattleshipGracia => new(at, [], null, [], null)
            {
                BattleshipGracia = await battleship.RemainingAsync(characterId, at, cancellationToken).ConfigureAwait(false),
            },
            UsageQuotaFamily.GothicParty => new(at, [], null, [], null, GothicParty:
                await gothicParty.ReadQuotaAtAsync(characterId, at, cancellationToken).ConfigureAwait(false)),
            UsageQuotaFamily.EpicRoad => new(at, [], null, [], null)
            {
                EpicRoadRemaining = await epicRoad.RemainingAsync(accountId, at, cancellationToken).ConfigureAwait(false),
            },
            UsageQuotaFamily.LostLand => new(at, [], null, [], null, LostLand:
                await lostLand.ReadQuotaAtAsync(characterId, at, cancellationToken).ConfigureAwait(false)),
            UsageQuotaFamily.ReviveCoin => new(at, [], null, [], null, ReviveCoinClaimed:
                await reviveCoins.ClaimedAsync(characterId, cancellationToken).ConfigureAwait(false)),
            UsageQuotaFamily.GoldSilverHorn => new(at, [], null, [], null, GoldSilverHorn:
                await goldSilverHorn.ReadQuotaAsync(characterId, cancellationToken).ConfigureAwait(false)),
            UsageQuotaFamily.HerasDungeon => new(at, [], null, [], null, Heras:
                await heras.ReadQuotaAsync(characterId, cancellationToken).ConfigureAwait(false)),
            UsageQuotaFamily.ThreeKingdoms => new(at, [], null, [], null, ThreeKingdoms:
                await threeKingdoms.ReadRemainingAsync(characterId, at, cancellationToken).ConfigureAwait(false),
                ThreeKingdomsProgress: await threeKingdoms.ReadProgressAsync(characterId, at, cancellationToken).ConfigureAwait(false)),
            UsageQuotaFamily.TournamentDungeon => new(at, [], null, [], null, Tournaments:
                await tournaments.ReadQuotaAsync(characterId, cancellationToken).ConfigureAwait(false)),
            UsageQuotaFamily.AltarDungeon => new(at, [], null, [], null, Altars:
                await altars.ReadQuotaAsync(characterId, cancellationToken).ConfigureAwait(false)),
            UsageQuotaFamily.DespairTower => new(at, [], null, [], null, Despair:
                await despair.ReadStatusAsync(characterId, cancellationToken).ConfigureAwait(false)),
            UsageQuotaFamily.DimensionDungeon => new(at, [], null, [], null,
                await dimensions.ReadQuotaAsync(characterId, cancellationToken).ConfigureAwait(false)),
            UsageQuotaFamily.Consumable => new(at,
                await items.GetSnapshotAtAsync(characterId, at, cancellationToken).ConfigureAwait(false), null, [], null),
            UsageQuotaFamily.Premium => new(at, [],
                new(await premiums.For(accountId).ReadAtAsync(at, cancellationToken).ConfigureAwait(false)),
                await premiumUsage.ReadAtAsync(characterId, at, cancellationToken).ConfigureAwait(false), null),
            UsageQuotaFamily.MirrorDungeon => new(at, [], null, [],
                await quotas.ReadMirrorAsync(characterId,
                    daily.PeriodDay(at), cancellationToken).ConfigureAwait(false)),
        };
    }
}

internal sealed class UsageQuotaNotificationSubscriber(IEventService events) : IDomainEventSubscriber<UsageQuotaChanged>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<UsageQuotaChanged> message, CancellationToken cancellationToken)
    {
        _ = await events.ProjectAsync(new NotificationAudience.TheseCharacters([message.Payload.CharacterId]),
            new UsageQuotaViewChanged(message.Payload.CharacterId, message.Payload.Family), cancellationToken).ConfigureAwait(false);
    }
}
