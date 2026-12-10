using Dfo.Server.Abstractions.Events;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteOnTimeRewardLedger(SqliteDatabase database) : IOnTimeRewardLedger
{
    public async ValueTask<bool> TryRecordAsync(DateTimeOffset scheduledAt, int recipientCount, CancellationToken cancellationToken)
    {
        var inserted = false;
        await database.WriteAsync(async (command, ct) =>
        {
            command.CommandText = """
                INSERT INTO on_time_reward_occurrences(scheduled_at, recipient_count)
                VALUES ($at, $count)
                ON CONFLICT(scheduled_at) DO NOTHING
                """;
            command.Parameters.AddWithValue("$at", scheduledAt.ToUnixTimeSeconds());
            command.Parameters.AddWithValue("$count", recipientCount);
            inserted = await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false) == 1;
        }, cancellationToken).ConfigureAwait(false);
        return inserted;
    }
}
