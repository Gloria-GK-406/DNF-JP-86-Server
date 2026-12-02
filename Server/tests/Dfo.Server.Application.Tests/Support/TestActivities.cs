using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.PrivateStore;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Activities;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Support;

/// <summary>The real activity admission over owners a hand-built judgement already has.</summary>
/// <remarks>
/// For a test that builds a judgement by hand and so has to hand it the admission the composition would: the owners
/// it names are read through the production readers, and every other owner is absent, which an admission only reads
/// when its row names it.
/// </remarks>
internal static class TestActivities
{
    /// <summary>The admission for which exactly <paramref name="current"/> are their accounts' current selections.</summary>
    /// <param name="activities">The store <paramref name="participation"/> writes, when it holds anything; else one nobody writes.</param>
    public static ICharacterActivityAdmission Admission(IReadOnlyList<SelectedSessionIdentity> current,
        IDungeonParticipationDomainService? participation = null, CharacterActivityStore? activities = null)
    {
        var sessions = TestRequired.Absent<ISelectedSessionDomainService>((method, args) =>
            method.Name == nameof(ISelectedSessionDomainService.Find) && args?[0] is Data.Accounts.AccountId account
                ? current.FirstOrDefault(session => session.AccountId == account)
                : null);
        return new CharacterActivityAdmission(new CharacterActivityReading(sessions, activities ?? new(TestRequired.TransactionScope(), sessions)),
            [
                new DungeonParticipationActivityReader(participation ?? TestRequired.Absent<IDungeonParticipationDomainService>()),
                new IllusionTowerSeatActivityReader(TestRequired.Absent<IIllusionTowerDomainService>()),
                new BossTowerSeatActivityReader(TestRequired.Absent<IBossTowerDomainService>()),
                new OrdinaryRunActivityReader(TestRequired.Absent<IDungeonRunQueryDomainService>()),
                new DuelSeatActivityReader(TestRequired.Absent<IPvpRoomQueryDomainService>()),
                new TradeActivityReader(TestRequired.Absent<IPlayerTradeDomainService>()),
                new StreetAssaultInvitationActivityReader(TestRequired.Absent<IStreetAssaultInvitationDomainService>()),
                new StreetAssaultBattleActivityReader(TestRequired.Absent<IStreetAssaultBattleDomainService>()),
                new PrivateStallActivityReader(TestRequired.Absent<IPrivateStoreQueryDomainService>()),
                new ExpertStoreActivityReader(TestRequired.Absent<IExpertStoreDomainService>()),
                new RaidRecruitmentActivityReader(TestRequired.Absent<IAntonRaidDomainService>()),
            ]);
    }
}
