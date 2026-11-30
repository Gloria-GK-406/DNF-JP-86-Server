using System.Buffers.Binary;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.GuildManagement;
using Dfo.Server.Protocol.Game.GuildRoster;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.GuildRepresentative;

public sealed record GuildRepresentativeRequest(GameMessageMetadata Metadata, byte[]? TargetName) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameGuildSetRepresentative;
}

internal sealed class GuildRepresentativeDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length < sizeof(int))
            return new GuildRepresentativeRequest(metadata, null);

        var length = BinaryPrimitives.ReadInt32LittleEndian(body);
        return new GuildRepresentativeRequest(metadata,
            length is > 0 and <= ChatDString.DecodedNameLimit && length == body.Length - sizeof(int)
                ? body[sizeof(int)..].ToArray() : null);
    }
}

public sealed class GuildRepresentativeHandler(ICommandBus commands)
    : ClientMessageHandler<GuildRepresentativeRequest>, IProtocolCommandMessageHandler<GameGuildRepresentativeCommand>
{
    protected override async ValueTask HandleMessageAsync(
        NetworkDispatchContext context, GuildRepresentativeRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameGuildRepresentativeCommand(context, message), ct).ConfigureAwait(false);
}

public sealed record GameGuildRepresentativeCommand(NetworkDispatchContext Dispatch, GuildRepresentativeRequest Request)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Request;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Request.Metadata);
}

internal sealed class GameGuildRepresentativeCommandHandler(
    ISelectedSessionDomainService sessions, IGuildMembershipDomainService guilds, IGuildMembershipQueryDomainService query,
    IChannelEntryDomainService channels, ICommandWorkUnits units, IGameCommandOutbox outbox,
    ICommandProjections projections) : ICommandHandler<GameGuildRepresentativeCommand, bool>
{
    public async ValueTask<bool> HandleAsync(
        CommandExecutionContext context, GameGuildRepresentativeCommand command, CancellationToken ct)
    {
        var request = command.Request;
        if (GameRequestFreshness.IsStale(request.Metadata))
            return false;

        var connection = command.Dispatch.Connection;
        if (!sessions.TryGetInWorld(connection.ConnectionId, out var actor))
            return await ReplyAsync(0x22).ConfigureAwait(false);
        if (request.TargetName is not { } name)
            return await ReplyAsync(0x16).ConfigureAwait(false);

        var recipient = new SelectedSessionRecipient(actor, connection, request.Metadata);
        var result = await units.WriteAsync(context, new("guild-representative", [recipient]), async (_, token) =>
        {
            var status = await guilds.SetRepresentativeAsync(actor.CharacterId, name, token).ConfigureAwait(false);
            return status == GuildMutationStatus.Success
                ? new SelectionResult(status, await query.ReadRosterEntriesAsync(actor.CharacterId, token).ConfigureAwait(false))
                : new SelectionResult(status, []);
        }, ct).ConfigureAwait(false);

        if (result.Status != GuildMutationStatus.Success)
            return await ReplyAsync(result.Status == GuildMutationStatus.CharacterUnavailable ? (byte)0x16 : (byte)0x22)
                .ConfigureAwait(false);

        await ReplyAsync(null).ConfigureAwait(false);
        // A21 pulls the all-member list on success. Other online members use the existing roster projection.
        var observers = result.Roster.Select(row => row.Membership.Character).Where(id => id != actor.CharacterId).ToArray();
        if (observers.Length != 0 &&
            await GuildRosterProjection.BuildAsync(result.Roster, sessions, channels, ct).ConfigureAwait(false) is { } roster)
            await projections.ProjectAsync(new NotificationAudience.TheseCharacters(observers), new GuildRosterChanged(roster), ct)
                .ConfigureAwait(false);
        return true;

        async ValueTask<bool> ReplyAsync(byte? error)
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId,
                new GuildManagementReply(ServerMessageType.GameGuildSetRepresentative, error), ct).ConfigureAwait(false);
            return !error.HasValue;
        }
    }

    private sealed record SelectionResult(GuildMutationStatus Status, IReadOnlyList<GuildRosterEntry> Roster);
}

internal static class GuildRepresentativeRegistration
{
    internal static void AddGuildRepresentativeSlice(this IServiceCollection services)
    {
        const ClientMessageType type = ClientMessageType.GameGuildSetRepresentative;
        services.AddGameCmdMessageDecoder<GuildRepresentativeDecoder>(type);
        services.AddProtocolCommandHandler<GameGuildRepresentativeCommand, bool, GameGuildRepresentativeCommandHandler>(
            new ProtocolCommandMessageBinding(type, typeof(GuildRepresentativeRequest)));
        services.RegisterProtocolMessageHandler<GuildRepresentativeHandler, GuildRepresentativeRequest, GameGuildRepresentativeCommand>(type);
    }
}
