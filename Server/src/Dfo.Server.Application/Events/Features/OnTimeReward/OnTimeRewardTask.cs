using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Mail;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Events;

internal sealed class OnTimeRewardTask(OnTimeRewardDomainService rewards, ICommandWorkUnits units, ILogger<OnTimeRewardTask> logger)
    : IScheduledGameplayTask
{
    private static readonly TimeSpan MaximumDelay = TimeSpan.FromSeconds(30);

    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext execution, ScheduledTaskContext scheduled,
        CancellationToken ct)
    {
        var delay = scheduled.StartedAt - scheduled.ScheduledAt;
        if (delay < TimeSpan.Zero || delay > MaximumDelay)
        {
            logger.LogWarning("On-time reward skipped for {ScheduledAt}: observed at {StartedAt}", scheduled.ScheduledAt, scheduled.StartedAt);
            return ScheduledTaskBusinessResult.Success;
        }

        var result = await units.WriteAsync(execution, new("event.on-time-reward", []),
            (_, token) => rewards.DeliverAsync(scheduled.ScheduledAt, token), ct).ConfigureAwait(false);
        if (result.Recorded)
            logger.LogInformation("On-time reward committed for {ScheduledAt}: {RecipientCount} accounts", scheduled.ScheduledAt, result.RecipientCount);
        return ScheduledTaskBusinessResult.Success;
    }
}

internal sealed class OnTimeRewardDomainService(IInWorldSessionSnapshotQuery sessions, IOnTimeRewardLedger ledger,
    IMailboxDomainService mailbox, OnTimeRewardRuleService rules)
{
    internal async ValueTask<(bool Recorded, int RecipientCount)> DeliverAsync(DateTimeOffset scheduledAt, CancellationToken ct)
    {
        var eligible = sessions.EnteredBy(scheduledAt);
        if (!await ledger.TryRecordAsync(scheduledAt, eligible.Count, ct).ConfigureAwait(false)) return (false, 0);

        var reward = rules.MailAt(scheduledAt);
        foreach (var recipient in eligible)
        {
            var letter = MailBuilder.FromSystem(recipient.CharacterId)
                .WithText("准点在线奖励", "感谢准点在线，请查收本期奖励。")
                .WithDeliveryKey(FormattableString.Invariant($"on-time-reward:{scheduledAt.ToUnixTimeSeconds()}:{recipient.AccountId.Value}"))
                .ExpiresAt(reward.ExpiresAt);
            if (reward.Gold is { } gold) letter.AddGold(gold.Amount);
            if (reward.Item is { } item) letter.AddStackable(item.ItemId, item.Count);
            await mailbox.SendAsync(letter.Build(), ct).ConfigureAwait(false);
        }
        return (true, eligible.Count);
    }
}
