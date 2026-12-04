using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteFourDayChallengePersistence(SqliteDatabase database) : IFourDayChallengePersistence
{
    public async ValueTask<bool> HasProgressAsync(string season, CancellationToken ct) =>
        await database.ReadFirstAsync("SELECT 1 FROM event_four_day_challenge WHERE season_id=@season LIMIT 1;",
            p => p.AddWithValue("@season", season), _ => new object(), ct) is not null;

    public ValueTask<FourDayChallengeProgress?> ReadAsync(string season, AccountId account, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT round_no,selected,progress,claimed FROM event_four_day_challenge
            WHERE season_id=@season AND account_id=@account;
            """, p => Bind(p, season, account), r => new FourDayChallengeProgress(r.GetInt32(0),
                checked((byte)r.GetInt32(1)), r.GetInt32(2), checked((uint)r.GetInt64(3))), ct);

    public async ValueTask SaveAsync(string season, AccountId account, FourDayChallengeProgress progress, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_four_day_challenge(season_id,account_id,round_no,selected,progress,claimed)
            VALUES(@season,@account,@round,@selected,@progress,@claimed)
            ON CONFLICT(season_id,account_id) DO UPDATE SET
                round_no=excluded.round_no,selected=excluded.selected,progress=excluded.progress,claimed=excluded.claimed;
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@round", progress.Round);
            p.AddWithValue("@selected", (int)progress.Selected);
            p.AddWithValue("@progress", progress.Progress);
            p.AddWithValue("@claimed", (long)progress.Claimed);
        }, ct);

    public async ValueTask<bool> TryCountClearAsync(int eventId, string season, AccountId account, Guid runId, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_consumed_runs(event_id,season_id,account_id,run_id) VALUES(@id,@season,@account,@run)
            ON CONFLICT DO NOTHING;
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@id", eventId);
            p.AddWithValue("@run", runId.ToString("N"));
        }, ct) == 1;

    private static void Bind(SqliteParameterCollection parameters, string season, AccountId account)
    {
        parameters.AddWithValue("@season", season);
        parameters.AddWithValue("@account", account.Value);
    }
}
