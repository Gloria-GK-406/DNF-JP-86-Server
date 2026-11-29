using Dfo.Server.Persistence.Schema;
using Microsoft.Data.Sqlite;

namespace DbMigrate.Tests;

public sealed class CharacterRenameMigrationTests
{
    [Fact]
    public void Version_53_keeps_existing_characters_and_adds_empty_rename_state()
    {
        var path = Unversioned.NewPath("character-rename-v53");
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                DROP TABLE character_rename_pending;
                DROP TABLE character_rename_history;
                INSERT INTO accounts(account_id,m_id) VALUES(1,'rename-migration');
                INSERT INTO characters(character_id,account_id,name,name_bytes)
                    VALUES(1,1,'Before',X'4265666F7265');
                PRAGMA user_version=53;
                """;
            command.ExecuteNonQuery();
            connection.Close();

            var result = Migrator.Migrate(path, backup: false);
            Assert.Equal((53L, (long)CharacterDatabaseSchema.Version), (result.From, result.To));

            connection.Open();
            command.CommandText = "SELECT hex(name_bytes) FROM characters WHERE character_id=1";
            Assert.Equal("4265666F7265", command.ExecuteScalar());
            command.CommandText = "SELECT count(*) FROM character_rename_pending";
            Assert.Equal(0L, command.ExecuteScalar());
            command.CommandText = "SELECT count(*) FROM character_rename_history";
            Assert.Equal(0L, command.ExecuteScalar());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }
}
