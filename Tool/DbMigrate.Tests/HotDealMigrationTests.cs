using Dfo.Server.Persistence.Schema;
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
            Assert.Equal((69L, (long)CharacterDatabaseSchema.Version), (migration.From, migration.To));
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

    [Fact]
    public void Version_seventy_preserves_sales_for_the_legacy_activation()
    {
        var path = Unversioned.NewPath("hot-deal-v70");
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                DROP TABLE hot_deal_purchases;
                CREATE TABLE hot_deal_purchases(account_id INTEGER NOT NULL, game_day INTEGER NOT NULL,
                    slot INTEGER NOT NULL CHECK(slot > 0), PRIMARY KEY(account_id,game_day));
                CREATE INDEX hot_deal_purchases_by_slot ON hot_deal_purchases(slot);
                INSERT INTO hot_deal_purchases VALUES(7,100,200),(8,100,200);
                PRAGMA user_version=70;
                """;
            command.ExecuteNonQuery();

            var migration = Migrator.Migrate(path, backup: false);
            Assert.Equal((70L, (long)CharacterDatabaseSchema.Version), (migration.From, migration.To));
            command.CommandText = "SELECT count(*) FROM hot_deal_purchases WHERE activation_id='first' AND game_day=100 AND slot=200;";
            Assert.Equal(2L, command.ExecuteScalar());
            command.CommandText = "INSERT INTO hot_deal_purchases VALUES('next',7,100,200);";
            Assert.Equal(1, command.ExecuteNonQuery());
            _ = Unversioned.Open(path);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }
}
