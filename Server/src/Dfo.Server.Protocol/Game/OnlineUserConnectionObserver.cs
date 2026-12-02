using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Application.Effects;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Protocol.Game.InitialConnection;

namespace Dfo.Server.Protocol.Game;

public sealed class OnlineUserConnectionObserver(
    IOnlineUserDomainService onlineUsers,
    ISelectedSessionDomainService selectedSessions,
    ICommandSessionDeparture departure,
    IChannelEntryDomainService channels,
    IServerConfigService serverConfig,
    IGameCommandOutbox gameSender,
    TimeProvider timeProvider, Dfo.Server.Abstractions.Accounts.IClientSettingsDomainService clientSettings) : INetworkConnectionLifecycleHandler
{
    public async ValueTask ConnectedAsync(
        CommandExecutionContext context, NetworkConnectionContext connection,
        CancellationToken cancellationToken)
    {
        if (connection.EndpointKind != NetworkEndpointKind.Game)
        {
            return;
        }

        var registered = onlineUsers.RegisterConnection(connection);
        try
        {
            var channel = await channels.ResolveAsync(connection.ListenerPort, cancellationToken)
                .ConfigureAwait(false);
            if (channel.ChannelId is < 1 or > byte.MaxValue)
            {
                throw new InvalidOperationException(
                    $"Game listener '{connection.ListenerPort}' does not resolve to a wire channel ID.");
            }

            await gameSender.RegisterNotiAsync(
                connection.ConnectionId,
                new GameInitialConnectionNotice(
                    channel.ChannelId,
                    timeProvider.GetUtcNow(),
                    serverConfig.GetConfig<string>(GameInitialConnectionConfigKeys.EndpointHost)),
                cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            onlineUsers.TryDisconnect(
                registered.OnlineUserId,
                connection.ConnectionId,
                registered.Generation);
            throw;
        }
    }

    public async ValueTask DisconnectedAsync(
        CommandExecutionContext context, NetworkConnectionContext connection,
        CancellationToken cancellationToken)
    {
        if (connection.EndpointKind != NetworkEndpointKind.Game)
        {
            return;
        }

        clientSettings?.ForgetConnection(connection.ConnectionId);
        if (!onlineUsers.TryGetByConnection(connection.ConnectionId, out var observed)
            || observed is null)
        {
            // Protocol rejection removes an unusable OnlineUser identity immediately. Its
            // asynchronously requested transport close can arrive here later, while the session it
            // had selected still reads as revoked and its other resources need full cleanup.
            if (selectedSessions.FindByConnection(connection.ConnectionId) is { } orphaned)
            {
                _ = await DepartSelectedAsync(context, orphaned).ConfigureAwait(false);
            }
            return;
        }

        var selected = selectedSessions.FindByConnection(connection.ConnectionId);
        var departedSelected = selected is not null
            && await DepartSelectedAsync(context, selected).ConfigureAwait(false);
        if (onlineUsers.TryGetByConnection(connection.ConnectionId, out var current)
            && current is not null && current.OnlineUserId == observed.OnlineUserId
            && (departedSelected || current.Generation == observed.Generation))
        {
            onlineUsers.TryDisconnectConnection(connection.ConnectionId);
            // Remove again by the observed session identity as well, and never remove a
            // replacement connection identity.
            clientSettings?.ForgetConnection(observed.SessionIdentity);
        }
    }

    private async ValueTask<bool> DepartSelectedAsync(CommandExecutionContext context, SelectedSessionIdentity selected)
    {
        // A command may have completed the exact departure before this observer ran. Never depart a
        // replacement selected by the same account or a reused connection identifier.
        if (selectedSessions.StandingOf(selected) is null)
        {
            return false;
        }

        try
        {
            await departure.DepartAsync(context, selected, notifyOwner: false, CancellationToken.None).ConfigureAwait(false);
        }
        catch (SessionDepartureFailure)
        {
            // The failed steps are already the request's failure, and what did settle has been delivered.
        }
        catch (Exception error)
        {
            // A delivery that failed on its own, or a departure that could not start.
            departure.RecordDisconnectedDeliveryFailure(context, error);
            // A closed transport still must release the matching online connection.
        }

        return true;
    }
}
