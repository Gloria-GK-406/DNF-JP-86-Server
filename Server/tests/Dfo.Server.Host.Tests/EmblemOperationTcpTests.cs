namespace Dfo.Server.Host.Tests;

public sealed class EmblemOperationTcpTests
{
    [Fact]
    public async Task Packaged_host_routes_both_emblem_commands_to_native_shaped_refusals()
    {
        await using var harness = await EndToEndHostHarness.StartAsync();
        await harness.VerifyEmblemOperationRefusalsAsync();
    }
}
