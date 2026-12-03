using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteMahjongPersistence(SqliteDatabase database) : IMahjongPersistence
{
    public async ValueTask<MahjongDay> ReadAsync(AccountId account, string season, long day, CancellationToken ct) =>
        await database.ReadFirstAsync(
            "SELECT state FROM event_mahjong_day WHERE season_id=@season AND account_id=@account AND day_start=@day;",
            parameters => BindDay(parameters, account, season, day),
            reader => JsonSerializer.Deserialize<MahjongDay>(reader.GetString(0))
                ?? throw new InvalidDataException("Invalid Mahjong daily state."), ct).ConfigureAwait(false) ?? new();

    public async ValueTask SaveAsync(AccountId account, string season, long day, MahjongDay state, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_mahjong_day(season_id,account_id,day_start,state)
            VALUES(@season,@account,@day,@state)
            ON CONFLICT(season_id,account_id,day_start) DO UPDATE SET state=excluded.state;
            """, parameters =>
            {
                BindDay(parameters, account, season, day);
                parameters.AddWithValue("@state", JsonSerializer.Serialize(state));
            }, ct).ConfigureAwait(false);

    public async ValueTask<bool> CreditRunAsync(AccountId account, string season, Guid run, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_consumed_runs(event_id,season_id,account_id,run_id)
            VALUES(@id,@season,@account,@run) ON CONFLICT DO NOTHING;
            """, parameters =>
            {
                parameters.AddWithValue("@id", MahjongDefinition.EventId);
                parameters.AddWithValue("@season", season);
                parameters.AddWithValue("@account", account.Value);
                parameters.AddWithValue("@run", run.ToString("N"));
            }, ct).ConfigureAwait(false) == 1;

    private static void BindDay(SqliteParameterCollection parameters, AccountId account, string season, long day)
    {
        parameters.AddWithValue("@season", season);
        parameters.AddWithValue("@account", account.Value);
        parameters.AddWithValue("@day", day);
    }
}
