using Dfo.Server.Persistence.Schema;
using Microsoft.Data.Sqlite;

namespace DbMigrate.Tests;

public sealed class SeriaCommissionMigrationTests
{
    [Fact]
    public void Version_ninety_nine_adds_empty_commission_tables_and_preserves_existing_accounts()
    {
        var path = Unversioned.NewPath("seria-v99");
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                DROP TABLE seria_commission_draw;
                DROP TABLE seria_commission_clear;
                DROP TABLE seria_commission;
                DROP TABLE event_dice_board;
                INSERT INTO accounts(account_id,m_id) VALUES(1,'retained');
                INSERT INTO event_configuration(event_id,revision,input) VALUES(2208,1,'{}');
                PRAGMA user_version=99;
                """;
            command.ExecuteNonQuery();

            var upgraded = Migrator.Migrate(path, backup: false);
            Assert.Equal((99L, (long)CharacterDatabaseSchema.Version), (upgraded.From, upgraded.To));
            command.CommandText = """
                SELECT (SELECT COUNT(*) FROM seria_commission)
                     + (SELECT COUNT(*) FROM seria_commission_clear)
                     + (SELECT COUNT(*) FROM seria_commission_draw);
                """;
            Assert.Equal(0L, command.ExecuteScalar());
            command.CommandText = "SELECT m_id FROM accounts WHERE account_id=1;";
            Assert.Equal("retained", command.ExecuteScalar());
            command.CommandText = "SELECT revision FROM event_configuration WHERE event_id=2208;";
            Assert.Equal(1L, command.ExecuteScalar());
            _ = Unversioned.Open(path);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }
}
