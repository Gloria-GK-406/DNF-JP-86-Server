using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Execution;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.TownDisguise;

internal sealed record TownDisguiseCancelRequest(GameMessageMetadata Metadata) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameCancelTownDisguise;
}

internal sealed class TownDisguiseCancelDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) => body.IsEmpty
        ? new TownDisguiseCancelRequest(metadata)
        : throw new InvalidDataException("DISGUISE_CANCEL has an empty body.");
}

internal sealed class TownDisguiseCancelHandler(ICommandBus commands)
    : ClientMessageHandler<TownDisguiseCancelRequest>, IProtocolCommandMessageHandler<GameCancelTownDisguiseCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, TownDisguiseCancelRequest request,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameCancelTownDisguiseCommand(context, request), ct).ConfigureAwait(false);
}

internal sealed record GameCancelTownDisguiseCommand(NetworkDispatchContext Dispatch, TownDisguiseCancelRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed record ExpireTownDisguisesCommand : ICommand<bool>;

internal sealed class TownDisguiseCommandHandler(ISelectedSessionDomainService sessions, ITownDisguiseDomainService disguises,
    ICharacterVisibleSessionDomainService visibility, ICommandProjections projections, TimeProvider clock)
    : ICommandHandler<GameCancelTownDisguiseCommand, bool>, ICommandHandler<ExpireTownDisguisesCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameCancelTownDisguiseCommand command,
        CancellationToken ct)
    {
        if (GameRequestFreshness.IsStale(command.Input.Metadata)
            || !sessions.TryGetInWorld(command.Dispatch.Connection.ConnectionId, out var session)
            || !disguises.ClearTownDisguise(session)) return false;

        await projections.ProjectAsync(new NotificationAudience.TheseSessions(visibility.Resolve(session)),
            new CharacterUserStateRefresh(session, PublicOnly: true), ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, ExpireTownDisguisesCommand command,
        CancellationToken ct)
    {
        var expired = disguises.ExpireTownDisguises(clock.GetUtcNow());
        foreach (var session in expired)
            await projections.ProjectAsync(new NotificationAudience.TheseSessions(visibility.Resolve(session)),
                new CharacterUserStateRefresh(session, PublicOnly: true), ct).ConfigureAwait(false);
        return expired.Count > 0;
    }
}

internal sealed class TownDisguiseExpiryTimer(TimeProvider clock, ICommandBus commands,
    ILogger<TownDisguiseExpiryTimer> logger) : TypedGameplayTimerSource(commands, logger)
{
    protected override string SourceName => "timer:TownDisguiseExpiry";

    protected override async Task RunRoundAsync(GameplayCallChain root, CancellationToken token) =>
        _ = await SubmitAsync(new ExpireTownDisguisesCommand(), root, SourceName, token).ConfigureAwait(false);

    protected override async Task ExecuteAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), clock);
        try
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
                await HostedAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }
}

internal static class TownDisguiseRegistration
{
    internal static void AddTownDisguiseSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<TownDisguiseCancelDecoder>(ClientMessageType.GameCancelTownDisguise);
        services.AddProtocolCommandHandler<GameCancelTownDisguiseCommand, bool, TownDisguiseCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameCancelTownDisguise, typeof(TownDisguiseCancelRequest)));
        services.RegisterProtocolMessageHandler<TownDisguiseCancelHandler, TownDisguiseCancelRequest, GameCancelTownDisguiseCommand>(
            ClientMessageType.GameCancelTownDisguise);
        services.AddInternalCommandHandler<ExpireTownDisguisesCommand, bool, TownDisguiseCommandHandler>();
        services.AddTypedGameplayTimer<TownDisguiseExpiryTimer>();
    }
}
