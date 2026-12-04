using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteHotDealPurchaseStore(SqliteDatabase database) : IHotDealPurchaseStore
{
    public async ValueTask<HotDealAvailability> ReadAsync(AccountId account, DateOnly gameDay, long slot, CancellationToken ct) =>
        (await database.ReadFirstAsync("""
            SELECT (SELECT count(*) FROM hot_deal_purchases WHERE slot=@slot),
                   EXISTS(SELECT 1 FROM hot_deal_purchases WHERE account_id=@account AND game_day=@day)
            """, p =>
            {
                p.AddWithValue("@account", account.Value);
                p.AddWithValue("@day", gameDay.DayNumber);
                p.AddWithValue("@slot", slot);
            }, r => new HotDealAvailability(r.GetInt32(0), r.GetBoolean(1)), ct).ConfigureAwait(false))!;

    public async ValueTask<bool> TryRecordAsync(AccountId account, DateOnly gameDay, long slot, int stock, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO hot_deal_purchases(account_id,game_day,slot)
            SELECT @account,@day,@slot WHERE (SELECT count(*) FROM hot_deal_purchases WHERE slot=@slot)<@stock
            ON CONFLICT(account_id,game_day) DO NOTHING
            """, p =>
            {
                p.AddWithValue("@account", account.Value);
                p.AddWithValue("@day", gameDay.DayNumber);
                p.AddWithValue("@slot", slot);
                p.AddWithValue("@stock", stock);
            }, ct).ConfigureAwait(false) == 1;
}
