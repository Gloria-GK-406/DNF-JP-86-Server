using Dfo.Server.Persistence.Schema;
using Microsoft.Data.Sqlite;

namespace DbMigrate.Tests;

public sealed class HotTimeMigrationTests
{
    [Fact]
    public void Version_sixty_three_adds_an_empty_hot_time_ledger_and_preserves_fatigue()
    {
        var path = Unversioned.NewPath("hot-time-v63");
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Pooling = false,
            }.ToString());
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                DROP TABLE hot_time_progress;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'kept');
                INSERT INTO character_fatigue VALUES(71,25,40,123456);
                PRAGMA user_version=63;
                """;
            command.ExecuteNonQuery();

            var result = Migrator.Migrate(path, backup: false);
            Assert.Equal((63L, (long)CharacterDatabaseSchema.Version), (result.From, result.To));
            command.CommandText = "SELECT count(*) FROM hot_time_progress;";
            Assert.Equal(0L, command.ExecuteScalar());
            command.CommandText = "SELECT used, consumed_today, updated_at FROM character_fatigue WHERE character_id=71;";
            using var row = command.ExecuteReader();
            Assert.True(row.Read());
            Assert.Equal((25, 40, 123456L), (row.GetInt32(0), row.GetInt32(1), row.GetInt64(2)));
            Assert.False(row.Read());
        }
        finally
        {
            using var pool = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
            SqliteConnection.ClearPool(pool);
            File.Delete(path);
        }
    }
}
