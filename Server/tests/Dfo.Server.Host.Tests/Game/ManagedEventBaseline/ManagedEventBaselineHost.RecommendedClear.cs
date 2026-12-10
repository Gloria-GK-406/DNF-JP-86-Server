using System.Globalization;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Mail;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.Mailbox;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

internal sealed partial class ManagedEventBaselineHost
{
    internal async Task ClearForRecommendedEventAsync(int dungeonId = 1, bool practice = false, bool cleared = true)
    {
        await PrepareSettlingRunAsync(dungeonId: dungeonId, consumesFatigue: true, practice: practice, cleared: cleared);
        await SendPreparedClearResultAsync();
    }

    internal Task RepeatClearResultAsync() => SendPreparedClearResultAsync();

    internal Task ReplayRecommendedClearAsync() => WriteAsync(async () =>
    {
        var run = Get<IDungeonRunQueryDomainService>().Find(Session.CharacterId)!;
        var clear = new DungeonClearSettled(Session.AccountId, Session.CharacterId, run.RunId, run.Layout.DungeonId,
            run.Difficulty, run.Layout.Mode.Kind, 86, Now)
        {
            ClearOpen = run.ClearOpen, ClearedAt = run.ClearedAt, IsPractice = run.Layout.IsPractice,
            ConsumesFatigue = run.Layout.ConsumesFatigue, Participated = true, Awarded = true,
        };
        await Get<IRecommendedClearDomainService>().RecordAsync(clear, default);
        return true;
    });

    internal ValueTask<int> DrainRecommendedClearMailAsync() =>
        Get<DomainEventDispatcher>().DrainOnceAsync(RecommendedClearRegistration.MailSubscriberId);

    internal ValueTask<int> DrainMailAlarmAsync() => Get<DomainEventDispatcher>().DrainOnceAsync("mail.arrival");

    internal Task<IReadOnlyList<MailView>> InboxAsync() =>
        WriteAsync(() => Get<IMailboxDomainService>().InboxAsync(Session.CharacterId));

    internal Task<GameMailboxOutcome> OpenMailboxAsync() => Get<ICommandBus>().SendAsync(
        new GameMailboxCommand(new(Connection), new MailboxOpenRequest(new(1, 0x0060, 0, 1)))).AsTask();

    internal Task<GameMailboxOutcome> ClaimAttachmentAsync(long attachmentId) => Get<ICommandBus>().SendAsync(
        new GameMailboxCommand(new(Connection), new MailboxClaimRequest(
            new(1, 0x005F, 0, 2), MailboxIds.Attachment(attachmentId)))).AsTask();

    internal Task<List<string>> ReadRecommendedClearsAsync() => host.ReadAsync("""
        SELECT day || ':' || COUNT(*) FROM event_recommended_clear_runs
        GROUP BY day ORDER BY day;
        """);

    internal Task SimulateMailWriteFailureAsync(bool fail) => host.ExecuteAsync(fail ? """
        CREATE TRIGGER reject_recommended_reward BEFORE INSERT ON mailbox_attachments
        BEGIN SELECT RAISE(ABORT, 'fixture mail write failed'); END;
        """ : "DROP TRIGGER reject_recommended_reward;");

    internal Task PrepareSecondCharacterAsync() => host.ExecuteAsync(FormattableString.Invariant($"""
        UPDATE characters SET level=86, exp=(SELECT exp FROM characters WHERE character_id=1),
            job={Job}, grow_type=2, town_id=1, area_id=2, name_bytes=X'54657374'
        WHERE character_id=47;
        """));

    internal static string RecommendedDayRow(DateOnly date, int count) =>
        date.DayNumber.ToString(CultureInfo.InvariantCulture) + ":" + count.ToString(CultureInfo.InvariantCulture);
}
