using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.EpicPieceShop;

internal sealed record GameEpicPieceShopCommand(NetworkDispatchContext Dispatch, EpicPieceShopRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class EpicPieceShopHandler(ICommandBus commands)
    : ClientMessageHandler<EpicPieceShopRequest>, IProtocolCommandMessageHandler<GameEpicPieceShopCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, EpicPieceShopRequest request,
        CancellationToken ct) => _ = await commands.SendAsync(new GameEpicPieceShopCommand(context, request), ct).ConfigureAwait(false);
}

internal sealed class GameEpicPieceShopCommandHandler(ISelectedSessionDomainService sessions, IEpicPieceShopDomainService shop,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock) : ICommandHandler<GameEpicPieceShopCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameEpicPieceShopCommand command, CancellationToken ct)
    {
        var request = command.Input;
        if (GameRequestFreshness.IsStale(request.Metadata)) return false;

        var connection = command.Dispatch.Connection;
        if (!sessions.TryGetInWorld(connection.ConnectionId, out var actor)) return false;

        var result = request.IsValid
            ? await units.WriteAsync(context, new("epic-piece-shop", [new(actor, connection, request.Metadata)]),
                (_, token) => shop.HandleAsync(actor, request.Action, request.TargetPieceId, token), ct).ConfigureAwait(false)
            : EpicPieceShopResult.Refused;
        await outbox.RegisterSessionExplicitAsync(actor, new(Frames(request.Action, result), []), ct).ConfigureAwait(false);
        return result.Succeeded;
    }

    private IReadOnlyList<IGameServerMessage> Frames(EpicPieceShopAction action, EpicPieceShopResult result)
    {
        List<IGameServerMessage> frames = [];
        if (result.Gold is { } gold)
            frames.Add(GameInventoryDelivery.CarriedGoldNotification(gold, clock.GetUtcNow()));
        if (result.Balances is { } balances)
            frames.Add(new EpicBookStateMessage(1, balances));
        frames.Add(new EpicPieceShopReply(action, result.Succeeded));
        // The appearance notification resets the client's counter on reentry. The repeated target
        // selection restores it, via the same acknowledgements that previously advanced it.
        for (var n = 0; n < result.RestoreListChanges; n++)
            frames.Add(new EpicPieceShopReply(EpicPieceShopAction.ChangeMaterials, true));
        if (result.Offer is { } offer)
            frames.Add(new EpicPieceShopMaterials(offer));
        return frames;
    }
}

internal static class EpicPieceShopRegistration
{
    internal static void AddEpicPieceShopSlice(this IServiceCollection services)
    {
        ClientMessageType[] types = [ClientMessageType.GameEpicPieceShopSelect,
            ClientMessageType.GameEpicPieceShopChange, ClientMessageType.GameEpicPieceShopComplete];
        services.AddProtocolCommandHandler<GameEpicPieceShopCommand, bool, GameEpicPieceShopCommandHandler>(
            [.. types.Select(type => new ProtocolCommandMessageBinding(type, typeof(EpicPieceShopRequest)))]);
        foreach (var type in types)
        {
            services.AddGameCmdMessageDecoder<EpicPieceShopDecoder>(type);
            services.RegisterProtocolMessageHandler<EpicPieceShopHandler, EpicPieceShopRequest, GameEpicPieceShopCommand>(type);
        }
        services.AddGameCmdMessageEncoder<EpicPieceShopReply, EpicPieceShopReplyEncoder>();
        services.AddGameNotiMessageEncoder<EpicPieceShopAppearance, EpicPieceShopAppearanceEncoder>();
        services.AddGameNotiMessageEncoder<EpicPieceShopMaterials, EpicPieceShopMaterialsEncoder>();
    }
}
