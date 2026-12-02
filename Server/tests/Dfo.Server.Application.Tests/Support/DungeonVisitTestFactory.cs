using Dfo.Server.Testing;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Benefits;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Tests.Support;

internal static class DungeonVisitTestFactory
{
    public static DungeonVisitDomainService Create(IDungeonStructureRuleService layouts, IDungeonRunDomainService runs,
        IDungeonSelectionRuleService selection, IDungeonCellFactory cells, ICharacterDungeonDifficultyDomainService difficulties,
        IDungeonDifficultyRuleService difficultyRules, ICharacterFatigueDomainService fatigue, IIllusionTowerDomainService? tower = null,
        IDungeonEntryMaterialsDomainService? materials = null, ICharacterDomainService? characters = null,
        IDomainTransactionAccessor? transactions = null, IDungeonAdmissionDomainService? admission = null,
        ILuckyDungeonEntryBenefits? luckyCharacters = null, DungeonFatigueCosts? fatigueCosts = null,
        IDungeonAdmissionRuleService? admissionRules = null, ICharacterQuestLogDomainService? quests = null) =>
        new(layouts, runs, selection, cells, fatigue, admission ?? new DungeonAdmissionDomainService(difficulties,
            difficultyRules, fatigue, materials ?? TestRequired.Absent<Dfo.Server.Abstractions.World.IDungeonEntryMaterialsDomainService>(),
            characters ?? Dfo.Server.Application.Tests.Support.CurrentCharacterStub.Domain(new() { Progress = new(85, 0) }), tower ?? TestRequired.Absent<Dfo.Server.Abstractions.World.IllusionTower.IIllusionTowerDomainService>(),
            transactions: transactions ?? TestRequired.TransactionScope(), quotas: TestRequired.Absent<Dfo.Server.Abstractions.UsageQuotas.IUsageQuotaDomainService>(), events: TestRequired.Absent<Dfo.Server.Abstractions.DomainEvents.IEventService>(), sessions: TestRequired.Absent<Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService>(), onlineCharacters: TestRequired.Absent<Dfo.Server.Abstractions.Characters.IOnlineCharacterRuntimeDomainService>(), runs: TestRequired.Absent<Dfo.Server.Abstractions.World.IDungeonRunDomainService>(), admissionRules: admissionRules ?? TestRequired.AdmissionRulesFrom(layouts), participation: TestRequired.Absent<Dfo.Server.Abstractions.World.IDungeonParticipationDomainService>(), couples: new Dfo.Server.Application.World.CoupleDungeonRule(TestRequired.Absent<Dfo.Server.Application.Marriage.IMarriageRelations>()), quests: quests ?? TestRequired.Absent<ICharacterQuestLogDomainService>(), activityReading: new Dfo.Server.Application.Activities.CharacterActivityReading(TestRequired.Absent<Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService>()), participationActivity: new Dfo.Server.Application.Activities.DungeonParticipationActivityReader(TestRequired.Absent<Dfo.Server.Abstractions.World.IDungeonParticipationDomainService>()), towerSeatActivity: new Dfo.Server.Application.Activities.IllusionTowerSeatActivityReader(tower ?? TestRequired.Absent<Dfo.Server.Abstractions.World.IllusionTower.IIllusionTowerDomainService>()), runActivity: new Dfo.Server.Application.Activities.OrdinaryRunActivityReader(TestRequired.Absent<Dfo.Server.Abstractions.World.IDungeonRunDomainService>())), tower ?? TestRequired.Absent<Dfo.Server.Abstractions.World.IllusionTower.IIllusionTowerDomainService>(), luckyCharacters: luckyCharacters ?? new NoLuckyCharacters(), fatigueCosts: fatigueCosts ?? WithoutFatigueBenefits(fatigue), clock: TimeProvider.System, logger: Microsoft.Extensions.Logging.Abstractions.NullLogger<Dfo.Server.Application.World.DungeonVisitDomainService>.Instance,
            ancientGate: CreateAncientGateEntry(layouts, transactions ?? TestRequired.TransactionScope()));

    internal static AncientGateEntryDomainService CreateAncientGateEntry(
        IDungeonStructureRuleService layouts, IDomainTransactionAccessor transactions)
    {
        var parties = TestParties.Create();
        return new(parties, parties, layouts, transactions, new AncientGateRuleService());
    }

    internal static DungeonFatigueCosts WithoutFatigueBenefits(ICharacterFatigueDomainService fatigue) =>
        new(fatigue, TestRequired.Absent<IFatigueConsumptionQuery>(),
            new(new GameplayBenefitRegistry(), [], TimeProvider.System), new DungeonFatigueRuleService());

    internal sealed class NoLuckyCharacters : ILuckyDungeonEntryBenefits
    {
        public ValueTask<(IReadOnlyList<DungeonRunParticipant>, Dfo.Server.Data.Events.LuckyCharacterPeriod)> CaptureAsync(
            IReadOnlyList<DungeonRunParticipant> participants, DungeonLayout layout, DateTimeOffset now, CancellationToken ct) =>
            ValueTask.FromResult((participants, Dfo.Server.Data.Events.LuckyCharacterPeriod.Closed));
    }
}
