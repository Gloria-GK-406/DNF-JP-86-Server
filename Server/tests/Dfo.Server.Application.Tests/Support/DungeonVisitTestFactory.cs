using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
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
            characters ?? Dfo.Server.Application.Tests.Support.CurrentCharacterStub.Domain(new() { Progress = new(85, 0) }),
            transactions: transactions ?? TestRequired.TransactionScope(), quotas: TestRequired.Absent<Dfo.Server.Abstractions.UsageQuotas.IUsageQuotaDomainService>(), events: TestRequired.Absent<Dfo.Server.Abstractions.DomainEvents.IEventService>(), sessions: TestRequired.Absent<Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService>(), onlineCharacters: TestRequired.Absent<Dfo.Server.Abstractions.Characters.IOnlineCharacterRuntimeDomainService>(), runs: TestRequired.Absent<Dfo.Server.Abstractions.World.IDungeonRunDomainService>(), admissionRules: admissionRules ?? TestRequired.AdmissionRulesFrom(layouts), couples: new Dfo.Server.Application.World.CoupleDungeonRule(TestRequired.Absent<Dfo.Server.Application.Marriage.IMarriageRelations>()), quests: quests ?? TestRequired.Absent<ICharacterQuestLogDomainService>(), activityReading: Dfo.Server.Testing.TestRequired.ActivityReading(TestRequired.Absent<Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService>())), tower ?? TestRequired.Absent<Dfo.Server.Abstractions.World.IllusionTower.IIllusionTowerDomainService>(), luckyCharacters: luckyCharacters ?? new NoLuckyCharacters(), fatigueCosts: fatigueCosts ?? WithoutFatigueBenefits(fatigue), clock: TimeProvider.System, logger: Microsoft.Extensions.Logging.Abstractions.NullLogger<Dfo.Server.Application.World.DungeonVisitDomainService>.Instance,
            ancientGate: CreateAncientGateEntry(layouts, transactions ?? TestRequired.TransactionScope()),
            captureAntonie: new DisabledCaptureAntonie(), placements: new([], TimeProvider.System));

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
        public ValueTask<(IReadOnlyList<DungeonRunParticipant>, LuckyCharacterPeriod)> CaptureAsync(
            IReadOnlyList<DungeonRunParticipant> participants, DungeonLayout layout, DateTimeOffset now, CancellationToken ct) =>
            ValueTask.FromResult((participants, LuckyCharacterPeriod.Closed));
    }

    private sealed class DisabledCaptureAntonie : ICaptureAntonieDomainService
    {
        public ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset at,
            CancellationToken ct) => throw new NotSupportedException();

        public ValueTask<DungeonLayout> PrepareAsync(DungeonLayout layout, IReadOnlyList<DungeonRunParticipant> participants,
            DateTimeOffset startedAt, CancellationToken ct) => ValueTask.FromResult(layout);

        public ValueTask<CaptureAntonieResult?> SettleAsync(DungeonRunState run, CharacterId recipient, DateTimeOffset now,
            CancellationToken ct) => throw new NotSupportedException();
    }
}
