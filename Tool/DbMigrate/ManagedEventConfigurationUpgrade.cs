using Dfo.Server.Persistence.Schema;
using Microsoft.Data.Sqlite;

namespace DbMigrate;

internal static class ManagedEventConfigurationUpgrade
{
    internal static void Apply(SqliteConnection connection)
    {
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DROP TABLE event_configuration; DELETE FROM event_activation_state;";
        command.ExecuteNonQuery();
        CharacterDatabaseSchema.DeclareEventConfiguration(connection, transaction);
        transaction.Commit();
    }
}
