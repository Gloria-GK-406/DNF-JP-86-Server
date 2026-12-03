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
        // Refreshes describe configuration and activation state reset by this upgrade.
        command.CommandText = """
            DELETE FROM domain_event_deliveries WHERE event_id IN (
                SELECT event_id FROM domain_events WHERE event_type IN ('activity.configuration-changed', 'activity.activation-changed'));
            DELETE FROM domain_events WHERE event_type IN ('activity.configuration-changed', 'activity.activation-changed');
            DROP TABLE event_configuration;
            DELETE FROM event_activation_state;
            """;
        command.ExecuteNonQuery();
        CharacterDatabaseSchema.DeclareEventConfiguration(connection, transaction);
        transaction.Commit();
    }
}
