using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Application.Activities;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

public sealed class GhostIdentityIsolationTests
{
    [Fact]
    public async Task Departure_with_an_old_identity_preserves_the_replacement_session_when_connection_id_repeats()
    {
        using var fixture = new ShopFixture(services =>
            services.AddSingleton<IChannelEntryDomainService>(new StubChannelEntryPolicy()));
        var services = fixture.Services;
        var oldSession = fixture.Session;
        var replacementConnection = fixture.Connection with { };
        var selected = services.GetRequiredService<ISelectedSessionDomainService>();
        var registry = services.GetRequiredService<OnlineStateRegistry>();
        var runtime = services.GetRequiredService<IOnlineCharacterRuntimeDomainService>();
        var position = new CharacterPositionState(1, 0, 234, 56, 0);
        var storage = services.GetRequiredService<ICharacterLocationDomainService>();
        var stored = await storage.ReadAsync(oldSession.AccountId, oldSession.CharacterId, default);
        Assert.NotEqual(position, stored);
        var activities = services.GetRequiredService<CharacterActivityStore>();

        await TestGameplay.RunAsync(services, async () =>
        {
            Assert.True(runtime.EndExact(oldSession));
            Assert.True(selected.ReleaseExact(oldSession));
            Assert.True(registry.TryDisconnectConnection(fixture.Connection.ConnectionId));

            var user = registry.RegisterConnection(replacementConnection).OnlineUserId;
            registry.Authenticate(user, oldSession.AccountId);
            var replacement = SelectedSessionIdentity.Create(oldSession.AccountId, oldSession.CharacterId,
                replacementConnection.ConnectionId, registry.GetRequiredUser(user).Generation, replacementConnection.ListenerPort);
            selected.Select(replacement);
            selected.EnterWorld(replacement);
            runtime.Begin(replacement, new(1, 1, 0), position, true, 100);

            Assert.NotSame(fixture.Connection, replacementConnection);
            Assert.NotEqual(oldSession, replacement);
            Assert.False(selected.IsInWorld(oldSession));
            activities.Hold(CharacterActivity.TradeUnaccepted, replacement, ActivityWrite.Immediate);

            var coordinator = services.GetRequiredService<SessionDepartureCoordinator>();
            var departure = await coordinator.CaptureAsync(oldSession, notifyOwner: false);
            using var footprint = new TestEffectFootprints.Lease(oldSession);
            await coordinator.DepartAsync(departure, footprint, default);
            Assert.True(selected.IsInWorld(replacement));
            Assert.Equal(position, runtime.PositionOf(replacement));
            Assert.Equal(CharacterActivity.TradeUnaccepted, activities.Read(replacement, CharacterActivity.TradeUnaccepted));
        });

        Assert.Equal(stored, await storage.ReadAsync(oldSession.AccountId, oldSession.CharacterId, default));
    }
}
