using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteSnorkelingPersistence(SqliteDatabase database) : ISnorkelingPersistence
{
    public async ValueTask<SnorkelingProgress> ReadAsync(AccountId account, string season, CancellationToken ct) =>
        await database.ReadFirstAsync("""
            SELECT game_day, dives_today, recommended_clears, ticket_used, total_dives, equipment_level
            FROM event_snorkeling_accounts WHERE account_id=@account AND season_id=@season;
            """, p => Bind(p, account, season),
            r => new SnorkelingProgress(r.GetInt64(0), r.GetInt32(1), r.GetInt32(2), r.GetBoolean(3), r.GetInt32(4), r.GetInt32(5)), ct)
            .ConfigureAwait(false) ?? new(0, 0, 0, false, 0, 0);

    public async ValueTask SaveAsync(AccountId account, string season, SnorkelingProgress state, CancellationToken ct)
    {
        await database.ExecuteAsync("""
            INSERT INTO event_snorkeling_accounts(account_id, season_id, game_day, dives_today, recommended_clears,
                ticket_used, total_dives, equipment_level)
            VALUES(@account, @season, @day, @dives, @clears, @ticket, @total, @equipment)
            ON CONFLICT(account_id, season_id) DO UPDATE SET game_day=excluded.game_day, dives_today=excluded.dives_today,
                recommended_clears=excluded.recommended_clears, ticket_used=excluded.ticket_used,
                total_dives=excluded.total_dives, equipment_level=excluded.equipment_level;
            """, p =>
            {
                Bind(p, account, season);
                p.AddWithValue("@day", state.GameDay);
                p.AddWithValue("@dives", state.DivesToday);
                p.AddWithValue("@clears", state.RecommendedClears);
                p.AddWithValue("@ticket", state.TicketUsed);
                p.AddWithValue("@total", state.TotalDives);
                p.AddWithValue("@equipment", state.EquipmentLevel);
            }, ct).ConfigureAwait(false);
    }

    public async ValueTask<bool> TryRecordClearAsync(int eventId, AccountId account, string season, Guid run, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_consumed_runs(event_id, season_id, account_id, run_id)
            VALUES(@event, @season, @account, @run) ON CONFLICT DO NOTHING;
            """, p =>
            {
                Bind(p, account, season);
                p.AddWithValue("@event", eventId);
                p.AddWithValue("@run", run.ToString("N"));
            }, ct).ConfigureAwait(false) == 1;

    private static void Bind(SqliteParameterCollection parameters, AccountId account, string season)
    {
        parameters.AddWithValue("@account", account.Value);
        parameters.AddWithValue("@season", season);
    }
}
