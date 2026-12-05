using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Mail;

namespace Dfo.Server.Application.World;

internal sealed class HalloweenTrainDomainService(
    IDungeonAdmissionDomainService admission, IDungeonVisitDomainService visits, HalloweenTrainRuleService rules,
    IEventManagementDomainService activities, DungeonRunStore runs, IMailboxDomainService mailbox,
    IDomainTransactionAccessor transactions, TimeProvider clock) : IHalloweenTrainDomainService
{
    public bool Supports(int dungeonId) => rules.Supports(dungeonId);

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext entry, CancellationToken ct)
    {
        if (rules.AdmissionRefusal(entry) is { } refusal)
            return DungeonEntryAttempt.Refused(refusal);
        if (!await activities.IsOpenAsync<HalloweenTrainEvent>(clock.GetUtcNow(), ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);

        DungeonLayout layout;
        try
        {
            layout = await rules.PrepareAsync(entry.Facts, Random.Shared.Next(), ct).ConfigureAwait(false);
        }
        catch (InvalidDataException error)
        {
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message);
        }
        return await admission.ExecuteAsync(entry, rules.AdmissionOptions,
            (receipt, token) => visits.EnterGrantedPartyAsync(entry.Participants, layout, entry.Facts, receipt, token), ct)
            .ConfigureAwait(false);
    }

    public async ValueTask<bool> SettleAsync(CharacterId character, uint sections, uint candyCarts, DateTimeOffset at, CancellationToken ct)
    {
        if (runs.Find(character) is not
            { ModeState: DungeonRunModeState.HalloweenTrain state, Participants.Count: 1 } run
            || !run.ReadyParticipants.Contains(character) || run.DeadParticipants.Contains(character))
            return false;
        var result = new HalloweenTrainResult(sections, candyCarts);
        if (state.Result is { } previous) return previous == result;
        if (rules.Settlement(result, state.LoadedAt, at) is not { } decision) return false;

        var transaction = transactions.Current
            ?? throw new InvalidOperationException("Halloween train settlement requires a write transaction.");
        if (!runs.StageHalloweenTrainResult(transaction, character, run.RunId, state, result, decision.ReturnAt))
            return false;
        if (decision.Reward is { } reward)
            await mailbox.SendAsync(MailBuilder.FromSystem(character)
                .WithDeliveryKey($"halloween-train:{run.RunId.Value:N}:{character.Value}")
                .WithText("万圣节特快列车", "这是你在本趟列车挑战中收集的糖果。")
                .AddStackable(reward.ItemId, reward.Count).Build(), ct).ConfigureAwait(false);
        return true;
    }
}
