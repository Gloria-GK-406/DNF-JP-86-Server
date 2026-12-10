using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

internal sealed partial class ManagedEventBaselineHost
{
    internal Task AddDailyAttendanceAlternateAsync() => host.ExecuteAsync("""
        INSERT INTO characters(character_id,account_id,name,name_bytes,job,grow_type,level,exp,slot_index)
        SELECT 49,account_id,'alternate',X'416C7465726E617465',job,grow_type,level,exp,4 FROM characters WHERE character_id=1;
        """);

    internal Task SetDailyAttendanceMailFailureAsync(bool fail) => host.ExecuteAsync(fail
        ? "CREATE TRIGGER daily_attendance_fail BEFORE INSERT ON mailbox_messages BEGIN SELECT RAISE(ABORT,'fixture mail failure'); END;"
        : "DROP TRIGGER daily_attendance_fail;");

    internal ValueTask<DailyAttendanceState?> ReadDailyAttendanceAsync() =>
        Get<IDailyAttendanceDomainService>().StateAsync(Session.AccountId, Now, default);

    internal async Task<IReadOnlyList<byte[]>> ClaimDailyAttendanceAsync(bool stale = false)
    {
        outbound.Clear();
        var metadata = new GameMessageMetadata(1, 0x04E9, 0, 1) { InboundOrdinal = 1, SequenceIsFresh = !stale };
        var registration = Services.GetServices<GameMessageDecoderRegistration>()
            .Single(decoder => decoder.Selector == 1 && decoder.Type == 0x04E9);
        var decoder = (IGameMessageDecoder)Services.GetRequiredService(registration.DecoderType);
        Assert.Throws<InvalidDataException>(() => decoder.Decode(metadata, new byte[13]));
        var request = decoder.Decode(metadata, Enumerable.Repeat((byte)0xAD, 14).ToArray())!;
        await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), request, default);
        return DailyAttendanceFrames();
    }

    internal async Task<IReadOnlyList<byte[]>> SettleDailyAttendanceRunAsync(int dungeonId = 1, bool practice = false,
        bool cleared = true, bool repeat = false)
    {
        var run = await PrepareClearAsync(dungeonId, practice, cleared);
        await SubmitClearAsync();
        var frames = DailyAttendanceFrames();
        if (repeat)
        {
            await SubmitClearAsync();
            Assert.Empty(DailyAttendanceFrames());
        }
        await WriteAsync(() => Get<IDungeonRunDepartureDomainService>().EndAsync(Session.CharacterId, run.RunId));
        return frames;
    }

    internal async Task VerifyDailyAttendanceClearRollbackAsync()
    {
        var run = await PrepareClearAsync();
        await SetDailyAttendanceMailFailureAsync(true);
        // The settlement commits by itself; the attendance subscriber's failed mail rolls back only its own
        // transaction and leaves the delivery for retry.
        await SubmitClearAsync();
        Assert.Contains(host.Logs.Messages, message => message.Contains("daily-attendance.dungeon-clear"));
        Assert.Empty((await DailyAttendanceInboxAsync(Session.CharacterId)).SelectMany(mail => mail.Attachments));
        Assert.Equal(1, (await ReadDailyAttendanceAsync())!.RecommendedClears);
        await SetDailyAttendanceMailFailureAsync(false);
        Now = Now.AddSeconds(1);
        await DeliverClearFactsAsync();
        await WriteAsync(() => Get<IDungeonRunDepartureDomainService>().EndAsync(Session.CharacterId, run.RunId));
    }

    internal async Task VerifyDailyAttendanceClaimRollbackAsync()
    {
        await SetDailyAttendanceMailFailureAsync(true);
        var failure = await Record.ExceptionAsync(async () => await WriteAsync(() =>
            Get<IDailyAttendanceDomainService>().ClaimAsync(Session.AccountId, Session.CharacterId, Now, default)));
        Assert.NotNull(failure);
        Assert.Contains("fixture mail failure", failure.ToString());
        Assert.Empty(await DailyAttendanceInboxAsync(Session.CharacterId));
        Assert.All((await ReadDailyAttendanceAsync())!.CumulativeRewards,
            status => Assert.Equal(DailyAttendanceRewardState.Available, status));
        await SetDailyAttendanceMailFailureAsync(false);
    }

    internal ValueTask<IReadOnlyList<MailView>> DailyAttendanceInboxAsync(CharacterId receiver) =>
        TestUseCase.Mailbox(Services).InboxAsync(receiver);

    internal Task<MailClaimReceipt> TakeDailyAttendanceMailAsync(CharacterId receiver, long attachment) =>
        WriteAsync(() => Get<Dfo.Server.Abstractions.Mail.IMailboxDomainService>().ClaimAsync(receiver, attachment));

    private byte[][] DailyAttendanceFrames() => outbound.Entries
        .Where(entry => !entry.IsClose && entry.Connection.ConnectionId == Session.ConnectionId)
        .SelectMany(outbound.FramesOf).Where(frame => Opcode(frame) is 0x006C or 0x049D or 0x04E9).ToArray();
}
