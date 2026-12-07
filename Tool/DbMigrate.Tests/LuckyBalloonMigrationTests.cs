using Dfo.Server.Persistence.Schema;
using Microsoft.Data.Sqlite;

namespace DbMigrate.Tests;

public sealed class LuckyBalloonMigrationTests
{
    [Theory]
    [InlineData(66)]
    [InlineData(67)]
    public void Existing_accounts_and_event_history_survive_the_balloon_table_upgrade(int version)
    {
        var path = Unversioned.NewPath($"lucky-balloon-v{version}");
        string? backup = null;
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = path, Pooling = false }.ToString());
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = $"""
                DROP TABLE event_lucky_balloon;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO event_consumed_runs VALUES(2208,'season',7,'previous-run');
                INSERT INTO event_huge_pumpkin VALUES('pumpkin-test-season',3);
                PRAGMA user_version={version};
                """;
            command.ExecuteNonQuery();

            var result = Migrator.Migrate(path);
            backup = result.Backup;
            Assert.Equal(((long)version, (long)CharacterDatabaseSchema.Version), (result.From, result.To));
            Assert.True(File.Exists(backup));
            command.CommandText = "SELECT count(*) FROM event_lucky_balloon;";
            Assert.Equal(0L, command.ExecuteScalar());
            command.CommandText = "SELECT m_id FROM accounts WHERE account_id=7;";
            Assert.Equal("kept", command.ExecuteScalar());
            command.CommandText = "SELECT run_id FROM event_consumed_runs WHERE event_id=2208 AND account_id=7;";
            Assert.Equal("previous-run", command.ExecuteScalar());
            command.CommandText = "SELECT remaining_hp FROM event_huge_pumpkin WHERE season_id='pumpkin-test-season';";
            Assert.Equal(3L, command.ExecuteScalar());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
            if (backup is not null) File.Delete(backup);
        }
    }
}
