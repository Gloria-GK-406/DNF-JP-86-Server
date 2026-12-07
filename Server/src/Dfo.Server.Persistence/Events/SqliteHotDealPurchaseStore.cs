using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteHotDealPurchaseStore(SqliteDatabase database) : IHotDealPurchaseStore
{
    public async ValueTask<HotDealAvailability> ReadAsync(string activationId, AccountId account, DateOnly gameDay, long slot,
        CancellationToken ct) =>
        (await database.ReadFirstAsync("""
            SELECT (SELECT count(*) FROM hot_deal_purchases WHERE activation_id=@activation AND slot=@slot),
                   EXISTS(SELECT 1 FROM hot_deal_purchases WHERE activation_id=@activation AND account_id=@account AND game_day=@day)
            """, p =>
            {
                p.AddWithValue("@activation", activationId);
                p.AddWithValue("@account", account.Value);
                p.AddWithValue("@day", gameDay.DayNumber);
                p.AddWithValue("@slot", slot);
            }, r => new HotDealAvailability(r.GetInt32(0), r.GetBoolean(1)), ct).ConfigureAwait(false))!;

    public async ValueTask<bool> TryRecordAsync(string activationId, AccountId account, DateOnly gameDay, long slot, int stock,
        CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO hot_deal_purchases(activation_id,account_id,game_day,slot)
            SELECT @activation,@account,@day,@slot WHERE
                (SELECT count(*) FROM hot_deal_purchases WHERE activation_id=@activation AND slot=@slot)<@stock
            ON CONFLICT(activation_id,account_id,game_day) DO NOTHING
            """, p =>
            {
                p.AddWithValue("@activation", activationId);
                p.AddWithValue("@account", account.Value);
                p.AddWithValue("@day", gameDay.DayNumber);
                p.AddWithValue("@slot", slot);
                p.AddWithValue("@stock", stock);
            }, ct).ConfigureAwait(false) == 1;
}
