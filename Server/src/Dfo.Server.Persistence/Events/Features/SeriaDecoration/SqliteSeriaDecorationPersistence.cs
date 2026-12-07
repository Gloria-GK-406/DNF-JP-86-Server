using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteSeriaDecorationPersistence(SqliteDatabase database) : ISeriaDecorationPersistence
{
    public ValueTask<SeriaDecorationProgress?> ReadAsync(CharacterId character, string season, CancellationToken ct) =>
        database.ReadFirstAsync(
            "SELECT stage, issued, last_grant_day FROM event_seria_decoration WHERE character_id=@character AND season_id=@season;",
            p => Bind(p, character, season), row => new SeriaDecorationProgress(row.GetInt32(0), row.GetInt32(1), row.GetInt64(2)), ct);

    public async ValueTask<bool> HasProgressAsync(string season, CancellationToken ct) =>
        await database.ReadFirstAsync("SELECT season_id FROM event_seria_decoration WHERE season_id=@season LIMIT 1;",
            p => p.AddWithValue("@season", season), row => row.GetString(0), ct).ConfigureAwait(false) is not null;

    public async ValueTask SaveAsync(CharacterId character, string season, SeriaDecorationProgress progress, CancellationToken ct)
    {
        await database.ExecuteAsync("""
            INSERT INTO event_seria_decoration(character_id, season_id, stage, issued, last_grant_day)
            VALUES(@character, @season, @stage, @issued, @day)
            ON CONFLICT(character_id, season_id) DO UPDATE SET
                stage=excluded.stage, issued=excluded.issued, last_grant_day=excluded.last_grant_day;
            """, p =>
            {
                Bind(p, character, season);
                p.AddWithValue("@stage", progress.Stage);
                p.AddWithValue("@issued", progress.Issued);
                p.AddWithValue("@day", progress.LastGrantDay);
            }, ct).ConfigureAwait(false);
    }

    public async ValueTask ClearAsync(CancellationToken ct) =>
        _ = await database.ExecuteAsync("DELETE FROM event_seria_decoration;", _ => { }, ct).ConfigureAwait(false);

    private static void Bind(SqliteParameterCollection parameters, CharacterId character, string season)
    {
        parameters.AddWithValue("@character", character.Value);
        parameters.AddWithValue("@season", season);
    }
}
