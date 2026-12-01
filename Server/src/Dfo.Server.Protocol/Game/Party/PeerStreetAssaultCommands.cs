using Dfo.Server.Application.Commands;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.Party;

internal sealed partial class GameRequestPeerCommandHandler
{
    private async ValueTask<bool> InviteToStreetAssaultAsync(CommandExecutionContext execution,
        GameRequestPeerCommand command, CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection;
        if (!streetAssault.Enabled || GameRequestFreshness.IsStale(input.Metadata)
            || input.Tail.Length != 0 || input.PeerValue != 0
            || !sessions.TryGetInWorld(connection.ConnectionId, out var inviter)) return false;

        if (!sessions.TryGetInWorld(input.TargetWireUserId, out var invitee) || invitee == inviter
            || !await units.WriteAsync(execution,
                new("street-assault-invitation", [new(inviter, connection, input.Metadata), new(invitee, null)]),
                (_, token) => streetAssault.InviteAsync(inviter, invitee, token), ct).ConfigureAwait(false))
        {
            await StreetAssaultWire.SendAsync(sessions, outbox, inviter, ct,
                new GameServerNoticeMessage("街头争霸邀请未发出。请确认双方都在同一公共区域，且没有其它待处理邀请。"))
                .ConfigureAwait(false);
            return false;
        }

        await StreetAssaultWire.SendAsync(sessions, outbox, inviter, ct,
            new StreetAssaultWaitingMessage(invitee.WireUserId)).ConfigureAwait(false);
        await StreetAssaultWire.SendAsync(sessions, outbox, invitee, ct,
            new StreetAssaultInvitationMessage(inviter.WireUserId)).ConfigureAwait(false);
        return true;
    }
}

internal sealed partial class GameResponsePeerCommandHandler
{
    private async ValueTask<bool> RespondToStreetAssaultAsync(CommandExecutionContext execution,
        GameResponsePeerCommand command, CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection;
        if (!streetAssault.Enabled || GameRequestFreshness.IsStale(input.Metadata)
            || input.Tail.Length != 0 || input.PeerValue is not (0 or 1)
            || !sessions.TryGetInWorld(connection.ConnectionId, out var invitee)
            || streetAssault.FindResponse(invitee, input.InviterWireUserId) is not { } invitation) return false;

        IReadOnlyList<SelectedSessionRecipient> participants = input.PeerValue == 1 && streetBattles.Enabled
            ? [new(invitee, connection, input.Metadata), new(invitation.Inviter, null)]
            : [new(invitee, connection, input.Metadata)];
        var (accepted, entry) = await units.WriteAsync(execution,
            new("street-assault-answer", participants),
            async (_, token) =>
            {
                var capture = input.PeerValue == 1 && await streetAssault.CanAcceptAsync(invitation, token).ConfigureAwait(false);
                streetAssault.Close(invitation);
                return (capture, capture && streetBattles.Enabled ? streetBattles.Open(invitation) : null);
            }, ct).ConfigureAwait(false);

        logger.LogInformation("Street assault answer inviter={Inviter} invitee={Invitee} decision={Decision} capturedAcceptance={CapturedAcceptance}",
            invitation.Inviter.WireUserId, invitee.WireUserId, input.PeerValue, accepted);
        if (entry is not null)
        {
            await streetBattleProjection.EnteredAsync(entry, ct).ConfigureAwait(false);
        }
        else if (accepted && !streetBattles.Enabled)
        {
            var notice = new GameServerNoticeMessage("已收到街头争霸同意请求。本次仅验证邀请，双方留在城镇。");
            await StreetAssaultWire.SendAsync(sessions, outbox, invitee, ct, notice).ConfigureAwait(false);
            await StreetAssaultWire.SendAsync(sessions, outbox, invitation.Inviter, ct,
                new StreetAssaultInvitationClosedMessage(), notice).ConfigureAwait(false);
        }
        else
        {
            await StreetAssaultWire.SendAsync(sessions, outbox, invitation.Inviter, ct,
                new StreetAssaultInvitationClosedMessage()).ConfigureAwait(false);
        }
        return entry is not null || accepted && !streetBattles.Enabled;
    }
}
