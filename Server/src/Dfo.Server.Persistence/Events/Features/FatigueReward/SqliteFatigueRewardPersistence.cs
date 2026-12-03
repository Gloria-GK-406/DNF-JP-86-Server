using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteFatigueRewardPersistence(SqliteDatabase database) : IFatigueRewardPersistence
{
    public ValueTask<FatigueRewardProgress?> ReadAsync(AccountId account, string season, DateOnly day, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT points, recipient_id FROM event_fatigue_reward
            WHERE account_id=@account AND season_id=@season AND day=@day;
            """, p => Bind(p, account, season, day), r => new FatigueRewardProgress(r.GetInt32(0), !r.IsDBNull(1)), ct);

    public async ValueTask AddSpentAsync(AccountId account, string season, DateOnly day, int points, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_fatigue_reward(account_id, season_id, day, points)
            VALUES(@account,@season,@day,@points)
            ON CONFLICT(account_id, season_id, day) DO UPDATE SET points=MIN(points+excluded.points,2147483647);
            """, p => { Bind(p, account, season, day); p.AddWithValue("@points", points); }, ct).ConfigureAwait(false);

    public async ValueTask<bool> MarkClaimedAsync(AccountId account, string season, DateOnly day, int required,
        CharacterId recipient, CancellationToken ct) =>
        await database.ExecuteAsync("""
            UPDATE event_fatigue_reward SET recipient_id=@recipient
            WHERE account_id=@account AND season_id=@season AND day=@day AND recipient_id IS NULL AND points>=@required;
            """, p =>
            {
                Bind(p, account, season, day);
                p.AddWithValue("@required", required);
                p.AddWithValue("@recipient", recipient.Value);
            }, ct).ConfigureAwait(false) == 1;

    private static void Bind(SqliteParameterCollection p, AccountId account, string season, DateOnly day)
    {
        p.AddWithValue("@account", account.Value);
        p.AddWithValue("@season", season);
        p.AddWithValue("@day", day.DayNumber);
    }
}
