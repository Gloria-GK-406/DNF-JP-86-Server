using Microsoft.Data.Sqlite;

namespace DbMigrate.Tests;

public sealed class HotDealMigrationTests
{
    [Fact]
    public void Version_sixty_nine_adds_an_empty_ledger_and_preserves_existing_balances()
    {
        var path = Unversioned.NewPath("hot-deal-v69");
        string? backup = null;
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                DROP TABLE hot_deal_purchases;
                INSERT INTO accounts(account_id,m_id,cera) VALUES(7,'hot-deal-fixture',123);
                PRAGMA user_version=69;
                """;
            command.ExecuteNonQuery();

            var migration = Migrator.Migrate(path);
            backup = migration.Backup;
            Assert.Equal((69L, 70L), (migration.From, migration.To));
            command.CommandText = "SELECT count(*) FROM hot_deal_purchases;";
            Assert.Equal(0L, command.ExecuteScalar());
            command.CommandText = "SELECT cera FROM accounts WHERE account_id=7;";
            Assert.Equal(123L, command.ExecuteScalar());
            _ = Unversioned.Open(path);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
            if (backup is not null) File.Delete(backup);
        }
    }
}
