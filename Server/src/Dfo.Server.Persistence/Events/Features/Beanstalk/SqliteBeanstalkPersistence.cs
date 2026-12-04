using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteBeanstalkPersistence(SqliteDatabase database) : IBeanstalkPersistence
{
    public async ValueTask<int> ReadStageAsync(string season, CharacterId character, CancellationToken ct) =>
        (await database.ReadFirstAsync("""
            SELECT stage FROM event_beanstalk WHERE season_id=@season AND character_id=@character;
            """, p => Bind(p, season, character), row => new Stage(row.GetInt32(0)), ct).ConfigureAwait(false))?.Value ?? 0;

    public async ValueTask SaveStageAsync(string season, CharacterId character, int stage, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_beanstalk(season_id,character_id,stage) VALUES(@season,@character,@stage)
            ON CONFLICT(season_id,character_id) DO UPDATE SET stage=excluded.stage;
            """, p =>
        {
            Bind(p, season, character);
            p.AddWithValue("@stage", stage);
        }, ct).ConfigureAwait(false);

    private static void Bind(SqliteParameterCollection parameters, string season, CharacterId character)
    {
        parameters.AddWithValue("@season", season);
        parameters.AddWithValue("@character", character.Value);
    }

    private sealed record Stage(int Value);
}
