using Dfo.Server.Application.Authentication;
using Dfo.Server.Testing;

namespace Dfo.Server.Persistence.Tests.Accounts;

public sealed class AuthenticationConsumptionTests
{
    [Fact]
    public async Task ExactCredentialBindsAgainButWrongCredentialsAreRejected()
    {
        using var fixture = new AuthenticationFixture();
        await fixture.RegisterAsync("player", "test password");
        var login = await fixture.LoginAsync("player", "test password");
        Assert.Null(await fixture.Consume("000000", login.Ticket!));
        Assert.Null(await fixture.Consume(login.MId!, new string('A', 32)));
        Assert.Null(await fixture.Consume(login.MId!, new string('x', 32)));
        Assert.Null(await fixture.Consume(login.MId!, login.Ticket + "?"));
        var service = (Dfo.Server.Abstractions.Authentication.IAuthenticationDomainService)fixture.Services.GetService(typeof(Dfo.Server.Abstractions.Authentication.IAuthenticationDomainService))!;
        // Two binds can no longer overlap uncommitted: one gameplay job opens one unit of work at a time.
        await TestGameplay.RunAsync(fixture.Services, async () =>
        {
            await using var first = fixture.Scope.Begin();
            Assert.NotNull(await service.BindSessionAsync(new Dfo.Server.Data.Networking.NetworkConnectionId("first"), login.MId!, login.Ticket!, default));
            await first.CommitAsync(default);
        });
        Assert.NotNull(await fixture.Consume(login.MId!, login.Ticket!));
    }

    [Theory]
    [InlineData(null, 1800)]
    [InlineData("75", 75)]
    public async Task InitialExpiryIsExclusiveAndUsesTheConfiguredLifetime(string? configuredLifetime, int expectedLifetime)
    {
        using var fixture = new AuthenticationFixture(settings: configuredLifetime is null
            ? null
            : new() { ["LoginSession:InitialLifetimeSeconds"] = configuredLifetime });
        await fixture.RegisterAsync("player", "test password");
        var expectedExpiry = fixture.Clock.Now.AddSeconds(expectedLifetime);
        var login = await fixture.LoginAsync("player", "test password");
        Assert.NotNull(login.Ticket);
        Assert.Equal(expectedExpiry, login.ExpiresAtUtc);
        var service = fixture.Services.GetService(typeof(Dfo.Server.Abstractions.Authentication.IAuthenticationDomainService)) as Dfo.Server.Abstractions.Authentication.IAuthenticationDomainService;
        Assert.NotNull(service);
        await TestGameplay.RunAsync(fixture.Services, async () =>
        {
            await using (fixture.Scope.Begin())
                Assert.NotNull(await service.BindSessionAsync(new Dfo.Server.Data.Networking.NetworkConnectionId("test-binding"), login.MId!, login.Ticket, default));
        });
        fixture.Clock.Now = expectedExpiry.AddTicks(-1);
        Assert.NotNull(await fixture.Consume(login.MId!, login.Ticket));
        var replacementExpiry = fixture.Clock.Now.AddSeconds(expectedLifetime);
        var expiring = await fixture.LoginAsync("player", "test password");
        Assert.Equal(replacementExpiry, expiring.ExpiresAtUtc);
        fixture.Clock.Now = replacementExpiry;
        Assert.Null(await fixture.Consume(expiring.MId!, expiring.Ticket!));
        fixture.Clock.Now = fixture.Clock.Now.AddSeconds(1);
        Assert.Null(await fixture.Consume(expiring.MId!, expiring.Ticket!));
    }
}
