using Dfo.Server.Persistence.Schema;
using Microsoft.Data.Sqlite;

namespace DbMigrate;

internal static class HotDealActivationUpgrade
{
    internal static void CreateLegacyLedger(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS hot_deal_purchases(
                account_id INTEGER NOT NULL,
                game_day INTEGER NOT NULL,
                slot INTEGER NOT NULL CHECK(slot > 0),
                PRIMARY KEY(account_id,game_day)
            );
            CREATE INDEX IF NOT EXISTS hot_deal_purchases_by_slot ON hot_deal_purchases(slot);
            """;
        command.ExecuteNonQuery();
    }

    internal static void Apply(SqliteConnection connection)
    {
        using var transaction = connection.BeginTransaction();
        // The standalone Growth Support v70 candidate predates the Hot Deal ledger.
        if (!Shape.HasTable(connection, transaction, "hot_deal_purchases"))
        {
            CharacterDatabaseSchema.DeclareHotDealPurchases(connection, transaction);
        }
        else if (!Shape.HasColumn(connection, transaction, "hot_deal_purchases", "activation_id"))
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                DROP INDEX IF EXISTS hot_deal_purchases_by_slot;
                ALTER TABLE hot_deal_purchases RENAME TO hot_deal_purchases_v70;
                """;
            command.ExecuteNonQuery();
            CharacterDatabaseSchema.DeclareHotDealPurchases(connection, transaction);
            command.CommandText = """
                INSERT INTO hot_deal_purchases(activation_id,account_id,game_day,slot)
                SELECT 'first',account_id,game_day,slot FROM hot_deal_purchases_v70;
                DROP TABLE hot_deal_purchases_v70;
                """;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }
}
