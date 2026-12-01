using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.MarriageProposal;

internal sealed record WeddingDivorceNotification(byte Action) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameWeddingDivorceNotification;
}

internal sealed class WeddingDivorceEncoder : GameNotiMessageEncoder<WeddingDivorceNotification>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(WeddingDivorceNotification message) =>
        OnePayload(GameProtocol.WeddingDivorceNotificationType, new byte[] { message.Action });
}

internal sealed partial class GameMarriageCommandHandler
{
    private const byte ForceDivorceAction = 6;
    private const byte AgreementDivorceAction = 7;

    private async ValueTask RequestDivorceAsync(CommandExecutionContext execution, NetworkDispatchContext dispatch,
        WeddingProposalRequest request, SelectedSessionIdentity? actor, SelectedSessionIdentity? peer, CancellationToken ct)
    {
        var result = new MarriageDivorceResult(MarriageDivorceStatus.Unavailable);
        if (actor is not null && request.First == 0 && request.Second == 0)
        {
            if (request.Action == ForceDivorceAction && request.Target == 0)
                result = await WriteAsync(execution, dispatch, request.Metadata, "marriage.force-divorce", [actor],
                    (_, token) => divorce.ForceAsync(actor, token), ct).ConfigureAwait(false);
            else if (request.Action == AgreementDivorceAction && peer is not null)
                result = new(await WriteAsync(execution, dispatch, request.Metadata, "marriage.divorce-invite", [actor, peer],
                    (_, token) => divorce.InviteAsync(actor, peer, token), ct).ConfigureAwait(false));
        }

        var connection = dispatch.Connection.ConnectionId;
        var targets = result.Status == MarriageDivorceStatus.Succeeded && request.Action == AgreementDivorceAction
            && actor is not null && peer is not null && sessions.IsInWorld(peer)
            ? new[] { new GameExplicitMessageTarget(peer.ConnectionId, [new WeddingProposalNotification(actor.WireUserId, AgreementDivorceAction)]) }
            : [];
        await outbox.RegisterExplicitAsync(connection,
            new([new WeddingProposalAck(DivorceStatus(result.Status, -1), request.Target, request.Action)], targets),
            ct).ConfigureAwait(false);
        if (actor is not null && result.FormerPartner is { } partner)
            await ProjectDivorceAsync(connection, actor.CharacterId, partner, request.Action, result.CarriedGold, ct).ConfigureAwait(false);
    }

    private async ValueTask RespondToDivorceAsync(CommandExecutionContext execution, NetworkDispatchContext dispatch,
        WeddingResponseRequest response, SelectedSessionIdentity? actor, CancellationToken ct)
    {
        var result = new MarriageDivorceResult(MarriageDivorceStatus.Unavailable);
        MarriageDivorceInvitation? invitation = null;
        if (actor is not null && response.First == 0 && response.Second == 0 && response.Outcome <= 2)
        {
            invitation = await divorce.ReceivedAsync(actor, ct).ConfigureAwait(false);
            if (invitation is { } pending && (response.Target == 0 || response.Target == pending.Applicant.WireUserId))
                result = await WriteAsync(execution, dispatch, response.Metadata, "marriage.divorce-response", [actor],
                    (_, token) => divorce.RespondAsync(pending, response.Outcome, token), ct).ConfigureAwait(false);
        }

        var connection = dispatch.Connection.ConnectionId;
        var outcome = result.Status == MarriageDivorceStatus.Expired ? (byte)2 : response.Outcome;
        var status = result.Status == MarriageDivorceStatus.Expired
            ? (response.Outcome == 2 ? 0 : -3)
            : DivorceStatus(result.Status, -3);
        var targets = result.AnsweredInvitation is { } answered && sessions.IsInWorld(answered.Applicant)
            ? new[] { new GameExplicitMessageTarget(answered.Applicant.ConnectionId, [new WeddingResponseNotification(
                answered.Recipient.WireUserId, outcome, AgreementDivorceAction, result.Status == MarriageDivorceStatus.Expired ? 0 : status)]) }
            : [];
        await outbox.RegisterExplicitAsync(connection,
            new([new WeddingResponseAck(status, invitation?.Applicant.WireUserId ?? response.Target, AgreementDivorceAction, outcome)], targets),
            ct).ConfigureAwait(false);
        if (result.FormerPartner is { } partner && result.AnsweredInvitation is { } accepted)
            await ProjectDivorceAsync(connection, accepted.Applicant.CharacterId, partner, AgreementDivorceAction, result.CarriedGold, ct).ConfigureAwait(false);
    }

    private async ValueTask ExpireDivorceInvitationsAsync(CommandExecutionContext execution, CancellationToken ct)
    {
        foreach (var invitation in await divorce.ExpiredAsync(ct).ConfigureAwait(false))
        {
            if (await units.WriteAsync(execution, new("marriage.divorce-expiry", []),
                    (_, token) => divorce.ExpireAsync(invitation, token), ct).ConfigureAwait(false)
                && sessions.IsInWorld(invitation.Applicant))
                await outbox.RegisterNotiAsync(invitation.Applicant.ConnectionId,
                    new WeddingResponseNotification(invitation.Recipient.WireUserId, 2, AgreementDivorceAction), ct).ConfigureAwait(false);
        }
    }

    private async ValueTask ProjectDivorceAsync(NetworkConnectionId origin, CharacterId payer, CharacterId partner,
        byte action, int? balance, CancellationToken ct)
    {
        var gold = balance is { } value ? GameInventoryDelivery.CarriedGoldNotification(value, clock.GetUtcNow()) : null;
        await ProjectFormerSpouseAsync(origin, payer, action, gold, ct).ConfigureAwait(false);
        await ProjectFormerSpouseAsync(origin, partner, action, null, ct).ConfigureAwait(false);
    }

    private async ValueTask ProjectFormerSpouseAsync(NetworkConnectionId origin, CharacterId character, byte action,
        IGameServerMessage? gold, CancellationToken ct)
    {
        if (!sessions.TryGetInWorld(character, out var actor)) return;
        await marriageEnd.NotifyDivorceAsync(origin, actor, action, gold, ct).ConfigureAwait(false);
        var departure = await transit.LeaveCoupleRoomAsync(actor, ct).ConfigureAwait(false);
        await marriageEnd.RefreshAsync(origin, actor, departure, ct).ConfigureAwait(false);
    }

    private static int DivorceStatus(MarriageDivorceStatus status, int fallback) => status switch
    {
        MarriageDivorceStatus.Succeeded => 0,
        MarriageDivorceStatus.InsufficientFunds => -7,
        _ => fallback,
    };
}
