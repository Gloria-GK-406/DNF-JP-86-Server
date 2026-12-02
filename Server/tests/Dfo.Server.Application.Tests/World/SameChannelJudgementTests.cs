using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.World;

/// <summary>
/// The location owner answers whether two sessions are on the same channel from the channel each entered on,
/// not from the listener port, and keeps answering while a session is away from town.
/// </summary>
[Trait("Category", "Unit")]
public sealed class SameChannelJudgementTests
{
    private const int FirstListener = 10011;
    private const int SecondListener = 10012;

    [Fact]
    public void Two_sessions_that_entered_on_one_channel_are_on_the_same_channel() =>
        TestGameplay.Run(() =>
        {
            var service = new OnlineCharacterLocationDomainService();
            var a = Enter(service, 1, FirstListener, new TownAreaKey(11, 1, 1));
            var b = Enter(service, 2, FirstListener, new TownAreaKey(11, 2, 3));

            Assert.True(Query(service).AreOnSameChannel(a, b));
            Assert.True(Query(service).AreOnSameChannel(b, a));
        });

    [Fact]
    public void Sessions_on_different_channels_are_not() =>
        TestGameplay.Run(() =>
        {
            var service = new OnlineCharacterLocationDomainService();
            var a = Enter(service, 1, FirstListener, new TownAreaKey(11, 1, 1));
            var b = Enter(service, 2, SecondListener, new TownAreaKey(100, 1, 1));

            Assert.False(Query(service).AreOnSameChannel(a, b));
        });

    /// <remarks>
    /// The one case where the ports and the channel disagree: two listeners configured with one channel ID are
    /// one channel to the client, so they are one channel here.
    /// </remarks>
    [Fact]
    public void Sessions_on_two_listeners_configured_with_one_channel_are_on_the_same_channel() =>
        TestGameplay.Run(() =>
        {
            var service = new OnlineCharacterLocationDomainService();
            var a = Enter(service, 1, FirstListener, new TownAreaKey(11, 1, 1));
            var b = Enter(service, 2, SecondListener, new TownAreaKey(11, 1, 1));

            Assert.True(Query(service).AreOnSameChannel(a, b));
        });

    [Fact]
    public void A_session_away_from_town_keeps_the_channel_it_entered_on() =>
        TestGameplay.Run(() =>
        {
            var service = new OnlineCharacterLocationDomainService();
            var a = Enter(service, 1, FirstListener, new TownAreaKey(11, 1, 1));
            var b = Enter(service, 2, FirstListener, new TownAreaKey(11, 1, 1));
            var other = Enter(service, 3, SecondListener, new TownAreaKey(100, 1, 1));

            Assert.NotNull(service.Depart(b, TownAreaDepartureReason.DungeonEntry));

            Assert.True(Query(service).AreOnSameChannel(a, b));
            Assert.False(Query(service).AreOnSameChannel(other, b));

            var back = new TownAreaKey(11, 2, 1);
            Assert.NotNull(service.Arrive(b, back, Position(back), sharesTownPresence: true));
            Assert.True(Query(service).AreOnSameChannel(a, b));
        });

    [Fact]
    public void A_session_not_in_the_world_is_on_no_channel() =>
        TestGameplay.Run(() =>
        {
            var service = new OnlineCharacterLocationDomainService();
            var a = Enter(service, 1, FirstListener, new TownAreaKey(11, 1, 1));
            var ended = Enter(service, 2, FirstListener, new TownAreaKey(11, 1, 1));
            var neverEntered = Session(3, 1, FirstListener);

            Assert.True(service.End(ended));

            Assert.False(Query(service).AreOnSameChannel(a, ended));
            Assert.False(Query(service).AreOnSameChannel(ended, a));
            Assert.False(Query(service).AreOnSameChannel(a, neverEntered));
        });

    [Fact]
    public void A_replaced_session_is_on_no_channel_but_its_replacement_is() =>
        TestGameplay.Run(() =>
        {
            var service = new OnlineCharacterLocationDomainService();
            var a = Enter(service, 1, FirstListener, new TownAreaKey(11, 1, 1));
            var replaced = Enter(service, 2, FirstListener, new TownAreaKey(11, 1, 1));
            var replacement = Session(2, 2, FirstListener);
            var area = new TownAreaKey(11, 1, 1);
            service.Begin(replacement, area, Position(area), sharesTownPresence: true);

            Assert.False(Query(service).AreOnSameChannel(a, replaced));
            Assert.True(Query(service).AreOnSameChannel(a, replacement));
        });

    private static ISameChannelDomainService Query(OnlineCharacterLocationDomainService service) => service;

    private static SelectedSessionIdentity Enter(
        OnlineCharacterLocationDomainService service, int characterId, int listenerPort, TownAreaKey area)
    {
        var session = Session(characterId, 1, listenerPort);
        service.Begin(session, area, Position(area), sharesTownPresence: true);
        return session;
    }

    private static SelectedSessionIdentity Session(int characterId, long generation, int listenerPort) =>
        SelectedSessionIdentity.Create(
            new AccountId(characterId),
            new CharacterId(characterId),
            new NetworkConnectionId($"Game:{characterId}:{generation}"),
            generation,
            listenerPort);

    private static CharacterPositionState Position(TownAreaKey key) => new(key.TownId, key.AreaId, 100, 50, 1);
}
