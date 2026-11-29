using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Quests;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Characters;

internal sealed class CareerChangeDomainService(
    ISelectedSessionDomainService sessions, ITownAreaDomainService town, IDungeonParticipationDomainService dungeons,
    IPvpRoomQueryDomainService pvp, IPlayerTradeDomainService trade, ICharacterTable characters,
    ICharacterCareerChangeTable careers, ICharacterDomainService playable, CharacterSkillStateDomainService skills,
    CareerChangeRuleService rules, CareerChangeInventory inventory, CareerChangeQuests careerQuests, IEventService events,
    IDomainTransactionAccessor transactions) : ICareerChangeDomainService
{
    public async ValueTask<CareerChangeResult> ChangeAsync(SelectedSessionIdentity session, byte growType,
        BusinessSlot? bookSlot, DateTimeOffset at, CancellationToken ct)
    {
        if (transactions.Current is null)
            throw new InvalidOperationException("Career change requires a domain transaction.");
        if (!sessions.IsInWorld(session)
            || await characters.FindStandingAsync(session.CharacterId, ct).ConfigureAwait(false) is not { } standing)
            return new(CareerChangeStatus.InvalidState);

        var history = standing.CareerChange;
        CareerChangeResult Refuse(CareerChangeStatus status) => new(status, history.PaidCount);

        if (town.Find(session.CharacterId)?.Session != session || dungeons.Find(session.CharacterId) is not null
            || pvp.FindSeated(session.CharacterId) is not null)
            return Refuse(CareerChangeStatus.WrongPlace);
        if (trade.Find(session) is { Accepted: true }) return Refuse(CareerChangeStatus.Trading);

        var before = CharacterCareer.FromPacked(checked((byte)standing.Job), standing.GrowType);
        if (before.GrowType == 0) return Refuse(CareerChangeStatus.Unadvanced);
        if (before.GrowType == growType) return Refuse(CareerChangeStatus.SameCareer);
        if (growType is 0 or > 15) return Refuse(CareerChangeStatus.UnavailableCareer);
        var after = new CharacterCareer(before.Job, growType, before.Awakening);
        if (!await rules.SupportsAsync(after, ct).ConfigureAwait(false))
            return Refuse(CareerChangeStatus.UnavailableCareer);

        var cost = bookSlot is null ? rules.GoldCost(before, standing.Level, history) : null;
        if (bookSlot is null && cost is null) return Refuse(CareerChangeStatus.Level);
        if (await inventory.HasCareerEquipmentAsync(session.CharacterId, before, ct).ConfigureAwait(false))
            return Refuse(CareerChangeStatus.EquipmentConflict);
        var quests = await careerQuests.PrepareAsync(session, before, after, ct).ConfigureAwait(false);
        if (quests is null) return Refuse(CareerChangeStatus.AdvancementQuestCarried);

        IReadOnlyList<MaterialDebit>? debits = null;
        int? gold = null;
        if (bookSlot is { } source)
        {
            var payment = await inventory.ConsumeBookAsync(session, source, before, standing.Level, at, ct).ConfigureAwait(false);
            if (payment.Status != CareerChangeStatus.Changed) return Refuse(payment.Status);
            debits = payment.Debits;
        }
        else if (cost is > 0)
        {
            gold = await playable.Get(session.CharacterId).TrySpendGoldAsync(cost.Value, ct).ConfigureAwait(false);
            if (gold is null) return Refuse(CareerChangeStatus.InsufficientGold);
        }

        var paid = bookSlot is null;
        if (await careers.SetCareerAsync(session.CharacterId, before.PackedGrowType, after.PackedGrowType, history.PaidCount,
            paid, ct).ConfigureAwait(false) != 1)
            throw new InvalidOperationException("The character career changed during settlement.");
        await skills.ResetAfterCareerChangeAsync(session.CharacterId, after, checked((byte)standing.Level), ct).ConfigureAwait(false);
        await careerQuests.ApplyAsync(session, quests, ct).ConfigureAwait(false);
        await events.EnqueueAsync(new CharacterGrowTypeChanged(session.CharacterId, after.PackedGrowType) { IsCareerChange = true },
            ct).ConfigureAwait(false);

        var count = paid && history.PaidCount < int.MaxValue ? history.PaidCount + 1 : history.PaidCount;
        return new(CareerChangeStatus.Changed, count, gold, debits);
    }
}
