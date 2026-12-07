using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteHugePumpkinPersistence(SqliteDatabase database) : IHugePumpkinPersistence
{
    public async ValueTask<int?> RemainingHpAsync(string season, DateOnly day, CharacterId? participant, CancellationToken ct) =>
        (await database.ReadFirstAsync("""
            SELECT MIN(remaining_hp) FROM event_huge_pumpkin_daily_hits
            WHERE season_id=@season AND period_day=@day
            GROUP BY season_id,period_day
            HAVING @character IS NULL OR MAX(character_id=@character)=1;
            """, p =>
            {
                p.AddWithValue("@season", season);
                p.AddWithValue("@day", day.DayNumber);
                p.AddWithValue("@character", participant is { } character ? character.Value : DBNull.Value);
            }, r => new Progress(r.GetInt32(0)), ct))?.Hp;

    public async ValueTask RecordHitAsync(string season, DateOnly day, CharacterId characterId, int hp, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_huge_pumpkin_daily_hits(season_id,period_day,character_id,remaining_hp)
                VALUES(@season,@day,@character,@hp)
            ON CONFLICT(season_id,period_day,character_id) DO UPDATE SET remaining_hp=excluded.remaining_hp;
            """, p =>
            {
                p.AddWithValue("@season", season);
                p.AddWithValue("@day", day.DayNumber);
                p.AddWithValue("@character", characterId.Value);
                p.AddWithValue("@hp", hp);
            }, ct);

    private sealed record Progress(int Hp);
}
