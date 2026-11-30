namespace Dfo.Server.Host.Tests;

public sealed class AvatarDisjointTcpTests
{
    [Fact]
    public async Task Packaged_host_returns_native_refusal_for_unselected_and_truncated_requests()
    {
        await using var harness = await EndToEndHostHarness.StartAsync();
        await harness.VerifyGameCmdRefusalAsync(0x00CA, 0x13, [6, 2]);
    }
}
