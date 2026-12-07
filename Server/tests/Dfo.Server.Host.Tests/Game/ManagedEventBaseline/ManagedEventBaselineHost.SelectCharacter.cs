using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

internal sealed partial class ManagedEventBaselineHost
{
    internal static void RegisterIsolatedSelection(IServiceCollection services)
    {
        // The coordinator, entry body and publication are real. Substitute the PVF-dependent
        // character snapshot and omit unrelated feature slots in this projection fixture.
        services.RemoveAll<ISessionEntryParticipant>();
        services.AddSingleton<SelectCharacterPreparationService>();
        services.AddSingleton<ISelectCharacterPreparationDomainService, SelectCharacterContent>();
    }

    private sealed class SelectCharacterContent(SelectCharacterPreparationService preparation, IEventPlayerProjectionDomainService events,
        IQuestQueryDomainService quests, TimeProvider clock) : ISelectCharacterPreparationDomainService
    {
        public ValueTask<ActiveCharacterState> PreflightAsync(AccountId accountId, ushort rosterIndex, ChannelEntryIdentity channel,
            CancellationToken ct) => preparation.PreflightAsync(accountId, rosterIndex, channel, ct);

        public async ValueTask<SelectCharacterResult> ReadSnapshotAsync(ActiveCharacterState selected, AccountId accountId,
            ChannelEntryIdentity channel, CancellationToken ct)
        {
            var at = clock.GetUtcNow();
            var character = selected.Identity.CharacterId;
            var offers = await quests.ReadAvailableAsync(accountId, character, ct);
            var snapshot = CharacterContent.Entry(accountId, character, at, channel, offers);
            return snapshot with
            {
                CharacterEntry = snapshot.CharacterEntry with
                {
                    Quests = snapshot.CharacterEntry.Quests with { VisibilityFlags = new byte[30_000] },
                },
                Events = await events.ReadAtAsync(accountId, at, ct),
                RosterEntry = new(24, 24, 0, 0, 0, 0, []),
            };
        }
    }

    public Task SelectCharacterAsync() => SelectRosterCharacterAsync(0, 1);

    private async Task SelectRosterCharacterAsync(ushort rosterIndex, int characterId)
    {
        user = await GmTestPlayers.ConnectAsync(host, 1, TownPort);
        var request = new SelectCharacterRequest(new(1, 0x0004, 0, 1), RosterIndex: rosterIndex);
        Assert.True(await Get<ICommandBus>().SendAsync(new GameSelectCharacterCommand(new(Connection), request)));
        Assert.True(Get<ISelectedSessionDomainService>().TryGetInWorld(new CharacterId(characterId), out var selected));
        session = selected;
        Assert.Equal(Connection.ConnectionId, Session.ConnectionId);
    }

    public IReadOnlyList<byte[]> SelectedFrames => outbound.Entries
        .Where(entry => !entry.IsClose && entry.Connection.ConnectionId == Connection.ConnectionId)
        .SelectMany(outbound.FramesOf).ToArray();

    public IReadOnlyList<NetworkConnectionId> CloseRequests => outbound.Closes;
    public NetworkConnectionId PlayerConnection => Connection.ConnectionId;
    public bool PlayerIsInWorld => Get<ISelectedSessionDomainService>().TryGetInWorld(new CharacterId(1), out _);
}
