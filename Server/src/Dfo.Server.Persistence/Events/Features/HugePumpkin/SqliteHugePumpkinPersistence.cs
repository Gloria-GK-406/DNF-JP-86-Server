using Dfo.Server.Abstractions.Events;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteHugePumpkinPersistence(SqliteDatabase database) : IHugePumpkinPersistence
{
    public async ValueTask<int?> RemainingHpAsync(string season, CancellationToken ct) =>
        (await database.ReadFirstAsync("SELECT remaining_hp FROM event_huge_pumpkin WHERE season_id=@season;",
            p => p.AddWithValue("@season", season), r => new Progress(r.GetInt32(0)), ct))?.Hp;

    public async ValueTask SaveRemainingHpAsync(string season, int hp, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_huge_pumpkin(season_id,remaining_hp) VALUES(@season,@hp)
            ON CONFLICT(season_id) DO UPDATE SET remaining_hp=excluded.remaining_hp;
            """, p =>
            {
                p.AddWithValue("@season", season);
                p.AddWithValue("@hp", hp);
            }, ct);

    private sealed record Progress(int Hp);
}
