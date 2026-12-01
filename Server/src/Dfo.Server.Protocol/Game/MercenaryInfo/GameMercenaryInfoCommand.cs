using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Application.Commands;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.MercenaryInfo;

public sealed record GameMercenaryInfoCommand(NetworkDispatchContext Dispatch, MercenaryInfoRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class GameMercenaryInfoCommandHandler(
    IGameCommandOutbox sender,
    IOnlineUserQueryDomainService onlineUsers,
    IAdventureGroupDomainService adventureGroups,
    IMercenaryExpeditionDomainService expeditions, ILogger<MercenaryInfoHandler> logger)
    : ICommandHandler<GameMercenaryInfoCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution,
        GameMercenaryInfoCommand command, CancellationToken cancellationToken)
    {
        var context = command.Dispatch;
        // The client asks on the roster screen as well as in town, so the answer is the
        // authenticated account's, with or without a selected character. Nothing to count for a
        // connection that has not logged in.
        var reply = onlineUsers.TryGetByConnection(context.Connection.ConnectionId, out var online)
            && online?.AccountId is { } accountId
                ? new MercenaryInfoResponse(
                    await adventureGroups.ReadAsync(accountId, cancellationToken).ConfigureAwait(false),
                    await expeditions.ReadAsync(accountId, cancellationToken).ConfigureAwait(false))
                : new MercenaryInfoResponse(AdventureGroupStanding.None, []);
        logger.LogInformation("Mercenary info {ConnectionId}: adventure group level {Level}, {Point} points, {Count} mercenaries",
            context.Connection.ConnectionId, reply.AdventureGroup.Level, reply.AdventureGroup.Point, reply.Entries?.Count ?? 0);
        await sender.RegisterCmdAsync(
            context.Connection.ConnectionId,
            reply,
            cancellationToken).ConfigureAwait(false);
        return true;
    }
}
