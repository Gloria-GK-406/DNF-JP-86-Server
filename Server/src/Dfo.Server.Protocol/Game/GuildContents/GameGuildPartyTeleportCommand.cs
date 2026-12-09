using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.GuildInfo;
using Dfo.Server.Protocol.Game.Party;

namespace Dfo.Server.Protocol.Game.GuildContents;

public enum PartyTeleportSource : byte
{
    Unknown = 0,
    Aura = 1,
    Guild = 2,
}

public sealed record GuildPartyTeleportRequest(
    GameMessageMetadata Metadata, GuildPartyTeleportTarget? Target, PartyTeleportSource Source)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameGuildPartyTeleport;
}

internal sealed class GuildPartyTeleportDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 8
            ? new GuildPartyTeleportRequest(metadata,
                new(body[0], body[1], BinaryPrimitives.ReadInt16LittleEndian(body[2..]),
                    BinaryPrimitives.ReadInt16LittleEndian(body[4..]), body[6]),
                (PartyTeleportSource)body[7])
            : new GuildPartyTeleportRequest(metadata, null, PartyTeleportSource.Unknown);
}

internal sealed record GuildPartyTeleportReply(bool Accepted, byte TownId) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameGuildPartyTeleport;
}

internal sealed class GuildPartyTeleportReplyEncoder : GameCmdMessageEncoder<GuildPartyTeleportReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(GuildPartyTeleportReply message) =>
        OnePayload(message, message.Accepted ? GameCmdEnvelope.Accept([])
            // The failure branch reads a town byte, a dword and a byte before dispatching the error.
            : [0, 0x15, message.TownId, 0, 0, 0, 0, 0]);
}

public sealed class GuildPartyTeleportRequestHandler(ICommandBus commands)
    : ClientMessageHandler<GuildPartyTeleportRequest>, IProtocolCommandMessageHandler<GameGuildPartyTeleportCommand>
{
    protected override async ValueTask HandleMessageAsync(
        NetworkDispatchContext context, GuildPartyTeleportRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameGuildPartyTeleportCommand(context, message), ct).ConfigureAwait(false);
}

public sealed record GameGuildPartyTeleportCommand(NetworkDispatchContext Dispatch, GuildPartyTeleportRequest Request)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Request;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Request.Metadata);
}

internal sealed class GameGuildPartyTeleportCommandHandler(
    ISelectedSessionDomainService sessions,
    IGuildPartyTeleportDomainService planner,
    IAuraPartyTeleportDomainService aura,
    IGuildBenefitDomainService benefits, IGuildOverviewDomainService overviews,
    ICharacterLocationDomainService locations,
    IOnlineCharacterRuntimeDomainService online,
    ITownTransitDomainService transit,
    ITownAreaDomainService areas,
    ISelectedCharacterCurrentViewDomainService views,
    IMarriageHousingQueryDomainService housing,
    IPartyService parties,
    IPartyProjectionStateDomainService partyState,
    ICommandWorkUnits units,
    ICommandProjections projections,
    IGameCommandOutbox outbox) : ICommandHandler<GameGuildPartyTeleportCommand, bool>,
    ICommandHandler<GamePartyTeleportConfirmCommand, bool>
{
    public async ValueTask<bool> HandleAsync(
        CommandExecutionContext context, GameGuildPartyTeleportCommand command, CancellationToken ct)
    {
        var request = command.Request;
        if (GameRequestFreshness.IsStale(request.Metadata))
            return false;
        var connection = command.Dispatch.Connection;
        if (request.Source is not (PartyTeleportSource.Aura or PartyTeleportSource.Guild))
            return await RefuseAsync("无法发起组队传送。").ConfigureAwait(false);
        var isAura = request.Source == PartyTeleportSource.Aura;
        if (request.Target is not { } target || !sessions.TryGetInWorld(connection.ConnectionId, out var actor))
            return await RefuseAsync(isAura ? "无法发起光环组队传送。" : "无法发起公会组队传送。").ConfigureAwait(false);

        var prepared = await planner.PrepareAsync(actor, target, ct).ConfigureAwait(false);
        if (prepared.Plan is not { } plan)
            return await RefuseAsync(prepared.Refusal switch
            {
                GuildPartyTeleportRefusal.PartyLeaderRequired => isAura ? "请由队长发起光环组队传送。" : "请由队长发起公会组队传送。",
                GuildPartyTeleportRefusal.PartyNotTogether => "请让所有队员到同一城镇区域集合。",
                GuildPartyTeleportRefusal.DestinationLocked => "存在无法前往该地区的队员。",
                GuildPartyTeleportRefusal.AlreadyThere => "队伍已在目标位置。",
                _ => isAura ? "该地点无法使用光环组队传送。" : "该地点无法使用公会组队传送。",
            }).ConfigureAwait(false);

        if (isAura)
        {
            if (await aura.OpenAsync(PartyCharacterOf(actor), target, plan, ct).ConfigureAwait(false) is not { } invite)
                return await RefuseAsync("请确认已穿戴可组队传送的光环，且当前没有冷却或待确认请求。").ConfigureAwait(false);
            await outbox.RegisterCmdAsync(connection.ConnectionId, new GuildPartyTeleportReply(true, target.TownId), ct)
                .ConfigureAwait(false);
            await AuraPartyTeleportDelivery.PublishAsync(projections, new(invite, AuraPartyTeleportStage.Waiting), ct)
                .ConfigureAwait(false);
            return true;
        }

        var failure = await TravelAsync(context, plan, actor, actor, connection, request.Metadata, null, ct).ConfigureAwait(false);
        return failure is null || await RefuseAsync(failure).ConfigureAwait(false);

        async ValueTask<bool> RefuseAsync(string reason)
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId,
                new GuildPartyTeleportReply(false, request.Target?.TownId ?? 0), ct).ConfigureAwait(false);
            await outbox.RegisterNotiAsync(connection.ConnectionId, new GameServerNoticeMessage(reason), ct).ConfigureAwait(false);
            return false;
        }
    }

    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GamePartyTeleportConfirmCommand command,
        CancellationToken ct)
    {
        var request = command.Request;
        if (GameRequestFreshness.IsStale(request.Metadata))
            return false;
        var connection = command.Dispatch.Connection;
        if (request.Accepted is not { } accepted || !sessions.TryGetInWorld(connection.ConnectionId, out var actor)
            || aura.Respond(PartyCharacterOf(actor), accepted) is not { } decision)
            return false;

        var invite = decision.Invitation;
        switch (decision.Outcome)
        {
            case AuraPartyTeleportOutcome.Waiting:
                await PublishAsync(AuraPartyTeleportStage.Waiting).ConfigureAwait(false);
                return true;
            case AuraPartyTeleportOutcome.Declined:
                await PublishAsync(AuraPartyTeleportStage.Declined, actor.WireUserId).ConfigureAwait(false);
                return true;
            case AuraPartyTeleportOutcome.Cancelled:
                await PublishAsync(AuraPartyTeleportStage.Cancelled).ConfigureAwait(false);
                return false;
        }

        // A ready invitation was just validated against each member's town visit, so the leader's
        // current session is the very one that opened it.
        if (sessions.TryGetInWorld(invite.Leader.CharacterId, out var leader)
            && (await planner.PrepareAsync(leader, invite.Target, ct).ConfigureAwait(false)).Plan is { } plan
            && await TravelAsync(context, plan, leader, actor, connection, request.Metadata, invite, ct)
                .ConfigureAwait(false) is null)
            return true;

        await PublishAsync(AuraPartyTeleportStage.Cancelled).ConfigureAwait(false);
        return false;

        ValueTask PublishAsync(AuraPartyTeleportStage stage, ushort refusing = ushort.MaxValue) =>
            AuraPartyTeleportDelivery.PublishAsync(projections, new(invite, stage, refusing), ct);
    }

    private async ValueTask<string?> TravelAsync(CommandExecutionContext context, GuildPartyTeleportPlan plan,
        SelectedSessionIdentity leader, SelectedSessionIdentity requester, NetworkConnectionContext connection,
        GameMessageMetadata metadata, AuraPartyTeleportInvitation? invite, CancellationToken ct)
    {
        var priorViews = new List<(TownAreaMember Member, SelectCharacterResult View)>(plan.Members.Count);
        foreach (var member in plan.Members)
        {
            if (member.Area == plan.Destination && member.Position == plan.Position)
                continue;
            if (await views.TryLoadAsync(member.Session, ct).ConfigureAwait(false) is not { } current)
                return "队员状态已变化，请重新发起传送。";
            priorViews.Add((member, current));
        }

        var participants = plan.Members.Select(member => member.Session == requester
            ? new SelectedSessionRecipient(requester, connection, metadata)
            : new SelectedSessionRecipient(member.Session, null)).ToArray();
        var settlement = await units.WriteAsync(context, new(invite is null ? "guild-party-teleport" : "aura-party-teleport", participants), async (_, token) =>
        {
            if (plan.Members.Any(member => online.StandingOf(member.Session) != member)
                || (invite is not null && !await aura.CanCompleteAsync(invite, token).ConfigureAwait(false)))
                return new Settlement(GuildMutationStatus.CharacterUnavailable, GuildInfoPanel.Empty);

            if (invite is null)
            {
                var consumed = await benefits.ConsumeTeleportAsync(leader.CharacterId, token).ConfigureAwait(false);
                if (consumed.Status != GuildMutationStatus.Success)
                    return new Settlement(consumed.Status, GuildInfoPanel.Empty);
            }

            foreach (var (member, _) in priorViews)
                if (transit.StoredPositionAfter(member.Position, plan.Position) is { } stored)
                    await locations.PersistAsync(member.Session.AccountId, member.CharacterId, stored, token).ConfigureAwait(false);

            var panel = invite is null
                ? await GuildInfoPanel.ReadAsync(overviews, leader.CharacterId, token).ConfigureAwait(false)
                : GuildInfoPanel.Empty;
            return new Settlement(GuildMutationStatus.Success, panel);
        }, ct).ConfigureAwait(false);
        if (settlement.Status != GuildMutationStatus.Success)
            return settlement.Status == GuildMutationStatus.CharacterUnavailable
                ? "队员状态已变化，请重新发起传送。"
                : "公会组队传送剩余次数不足。";

        if (invite is not null)
            aura.StartCooldown(invite);

        var moved = new List<(TownAreaMember Member, SelectCharacterResult View, TownAreaMembershipChange Crossing)>(priorViews.Count);
        foreach (var (member, view) in priorViews)
            if (transit.Cross(member.Session, plan.Destination, plan.Position.X, plan.Position.Y,
                    sharesTownPresence: true, direction: plan.Position.Direction) is { } crossing)
                moved.Add((member, view, crossing));

        if (invite is null)
            await outbox.RegisterCmdAsync(connection.ConnectionId, new GuildPartyTeleportReply(true, plan.Position.TownId), ct)
                .ConfigureAwait(false);
        else
            await AuraPartyTeleportDelivery.PublishAsync(projections, new(invite, AuraPartyTeleportStage.Completed), ct)
                .ConfigureAwait(false);
        var partyTown = new PartyTownProjectionDelivery(parties, areas, sessions, projections, partyState);
        foreach (var (member, view, crossing) in moved)
            await TownMovementProjection.TownProjectTransferAsync(sessions, areas, projections, partyTown, views,
                housing, outbox, member.Session.ConnectionId, member.Session, view, member, ct, crossing.ClosedExpertStore).ConfigureAwait(false);

        if (invite is null)
            await projections.ProjectAsync(new NotificationAudience.TheseCharacters(
                settlement.Panel.Members.Select(member => member.Character).ToArray()), settlement.Panel, ct).ConfigureAwait(false);
        return null;
    }

    private static PartyCharacterSnapshot PartyCharacterOf(SelectedSessionIdentity session) =>
        new(session.AccountId, session.CharacterId, session.WireUserId, null);

    private sealed record Settlement(GuildMutationStatus Status, GuildInfoPanel Panel);
}
