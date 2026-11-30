namespace Dfo.Server.Host.Tests;

public sealed class EquipmentLockTcpTests
{
    [Dfo.Server.Testing.PvfFact]
    public async Task Packaged_host_restores_the_pending_lock_after_restart_and_sends_completion_at_deadline()
    {
        var snapshot = Path.Combine(Path.GetTempPath(), $"equipment-lock-{Guid.NewGuid():N}.db");
        try
        {
            await using (var initial = await EndToEndHostHarness.StartAsync())
                await initial.PrepareEquipmentLockSnapshotAsync(snapshot);

            await using var restarted = await EndToEndHostHarness.StartAsync(snapshot);
            await restarted.VerifyEquipmentLockAfterRestartAsync();
        }
        finally
        {
            File.Delete(snapshot);
        }
    }
}
