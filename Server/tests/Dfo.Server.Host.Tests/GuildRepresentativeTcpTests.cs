using Dfo.Server.Testing;

namespace Dfo.Server.Host.Tests;

public sealed class GuildRepresentativeTcpTests
{
    [PvfFact]
    public async Task Same_account_guild_representative_switch_and_leave_remain_consistent_across_logins()
    {
        await using var host = await EndToEndHostHarness.StartAsync();
        await host.VerifyGuildRepresentativeAsync();
    }
}
