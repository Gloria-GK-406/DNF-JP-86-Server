using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.Snorkeling;

public sealed record GameSnorkelingCommand(NetworkDispatchContext Dispatch, SnorkelingRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class GameSnorkelingCommandHandler(ISelectedSessionDomainService sessions, IOnlineUserQueryDomainService users,
    ISnorkelingDomainService snorkeling, IOnlineCharacterRuntimeDomainService characters,
    TimeProvider clock, ICommandWorkUnits units, IGameCommandOutbox outbox) : ICommandHandler<GameSnorkelingCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameSnorkelingCommand command, CancellationToken ct)
    {
        var input = command.Input;
        if (GameRequestFreshness.IsStale(input.Metadata)) return false;

        var connection = command.Dispatch.Connection;
        if (sessions.FindByConnection(connection.ConnectionId) is not { } session || !sessions.IsInWorld(session)
            || !users.TryGetByConnection(connection.ConnectionId, out var user)
            || user is null || !ReferenceEquals(user.Connection, connection)) return false;

        if (characters.StandingOf(session) is null || input.Action > 1)
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId, new SnorkelingResponse(false, input.Action), ct).ConfigureAwait(false);
            return false;
        }

        var recipient = new SelectedSessionRecipient(session, connection, input.Metadata);
        var now = clock.GetUtcNow();
        var result = input.Action == 0 ? null
            : (await units.WriteAsync(execution, new("DiveSnorkeling", [recipient]), async (_, token) =>
                new DiveOutcome(await snorkeling.DiveAsync(session, now, token).ConfigureAwait(false)), ct).ConfigureAwait(false)).Result;
        var state = result?.State ?? (await units.ReadOnlyAsync(execution, new("ReadSnorkeling", [recipient]), async token =>
            new SnorkelingSnapshot(await snorkeling.ReadAsync(session.AccountId, now, token).ConfigureAwait(false)), ct)
            .ConfigureAwait(false)).State;
        var succeeded = input.Action == 0 ? state is not null : result is not null;
        var response = new SnorkelingResponse(succeeded, input.Action, result?.Animation ?? 0);
        if (state is null)
            await outbox.RegisterCmdAsync(connection.ConnectionId, response, ct).ConfigureAwait(false);
        else
            await outbox.RegisterBatchAsync(connection, [response, new SnorkelingStateMessage(state)], ct).ConfigureAwait(false);
        return succeeded;
    }

    private sealed record DiveOutcome(SnorkelingResult? Result);
}

internal sealed record SnorkelingSnapshot(SnorkelingProgress? State);
