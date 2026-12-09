using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Execution;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Parties;
using Dfo.Server.Protocol.Game.CharacterDeath;
using Dfo.Server.Protocol.Game.DeleteItem;
using Dfo.Server.Protocol.Game.DungeonClear;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.FinishLoading;
using Dfo.Server.Protocol.Game.GroundPickup;
using Dfo.Server.Protocol.Game.IllusionTowerContinue;
using Dfo.Server.Protocol.Game.IllusionTowerInfo;
using Dfo.Server.Protocol.Game.IllusionTowerMap;
using Dfo.Server.Protocol.Game.IllusionTowerRanking;
using Dfo.Server.Protocol.Game.IllusionTowerReward;
using Dfo.Server.Protocol.Game.MonsterDeath;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Protocol.Game.Weakness;
using Dfo.Server.Protocol.Game;
using Microsoft.Extensions.Hosting;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Party;
using Microsoft.Extensions.Logging;
namespace Dfo.Server.Protocol.Game.TownProjection;

public sealed record GameSetUserAreaCommand(NetworkDispatchContext Dispatch, SetUserAreaRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}
public sealed record GameSetUserPositionCommand(NetworkDispatchContext Dispatch, SetUserPositionRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}
internal sealed partial class GameTownMovementCommandHandler :
    ICommandHandler<GameSetUserAreaCommand, bool>, ICommandHandler<GameSetUserPositionCommand, bool>
{
    private readonly ISelectedSessionDomainService sessions;
    private readonly ITownAreaDomainService townAreas;
    private readonly ICommandProjections projections;
    private readonly IPartyProjectionStateDomainService projectionState;
    private readonly ILogger logger;
    private readonly ISelectedCharacterCurrentViewDomainService currentViews;
    private readonly IOnlineCharacterRuntimeDomainService onlineCharacters;
    private readonly ITownMovementDomainService towns;
    private readonly IMarriageHousingQueryDomainService housing;
    private readonly IPartyService parties;

    private readonly IChannelEntryDomainService channels;
    private readonly ICharacterLocationDomainService persistence;
    private readonly IMarriageQueryDomainService marriage;
    private readonly ITownTransitDomainService transit;
    private readonly ITownEntryReadinessDomainService townReadiness;
    private readonly ICharacterDomainService characters;
    private readonly IExperienceCapsuleDomainService growthCapsules;
    private readonly IAccountHonorDomainService honor;
    private readonly ICommandWorkUnits units;
    private readonly IGameCommandOutbox outbox;
    private readonly TimeProvider clock;
    private readonly IPublicUpgradeRoomDomainService publicUpgradeRooms;
    private readonly PublicUpgradeProjection publicUpgrade;
    private readonly ManagedEventClientProjection eventFrames;
    public GameTownMovementCommandHandler(ISelectedSessionDomainService sessions, ISelectedCharacterCurrentViewDomainService currentViews,
        IOnlineCharacterRuntimeDomainService onlineCharacters, ITownAreaDomainService townAreas, IChannelEntryDomainService channels,
        ITownMovementDomainService towns, ICharacterLocationDomainService persistence, ICommandWorkUnits units,
        ICommandProjections projections, IGameCommandOutbox outbox, IPartyService parties,
        IPartyProjectionStateDomainService projectionState, ILogger<GameTownMovementCommandHandler> logger,
        IMarriageQueryDomainService marriage, IMarriageHousingQueryDomainService housing,
        ITownTransitDomainService transit, ITownEntryReadinessDomainService townReadiness,
        ICharacterDomainService characters, IExperienceCapsuleDomainService growthCapsules,
        IAccountHonorDomainService honor, TimeProvider clock, IPublicUpgradeRoomDomainService publicUpgradeRooms,
        PublicUpgradeProjection publicUpgrade, ManagedEventClientProjection eventFrames)

    {
        this.sessions = sessions; this.townAreas = townAreas; this.projections = projections; this.projectionState = projectionState; this.logger = logger; this.currentViews = currentViews; this.onlineCharacters = onlineCharacters; this.towns = towns; this.housing = housing; this.parties = parties; this.channels = channels; this.persistence = persistence; this.units = units; this.outbox = outbox; this.marriage = marriage; this.transit = transit;
        this.townReadiness = townReadiness;
        this.characters = characters;
        this.growthCapsules = growthCapsules;
        this.honor = honor;
        this.clock = clock;
        this.publicUpgradeRooms = publicUpgradeRooms;
        this.publicUpgrade = publicUpgrade;
        this.eventFrames = eventFrames;
    }
    public ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameSetUserAreaCommand command, CancellationToken cancellationToken) =>
        AreaAsync(execution, command.Dispatch, command.Input, cancellationToken);
    private async ValueTask<bool> AreaAsync(CommandExecutionContext execution, NetworkDispatchContext context, SetUserAreaRequest message, CancellationToken cancellationToken)
    {
        var session = sessions.FindByConnection(context.Connection.ConnectionId);
        if (session is null)
        {
            logger.LogWarning(
                "Set user area {ConnectionId}: no selected session, ignoring {TownId}:{AreaId}",
                context.Connection.ConnectionId,
                message.TownId,
                message.AreaId);
            return false;
        }

        // Where the character stands is asked for here alongside the published session because the
        // refusal below reports where the character stays.
        var result = await currentViews.TryLoadAsync(session, cancellationToken).ConfigureAwait(false);
        if (!sessions.IsInWorld(session)
            || result is null
            || onlineCharacters.StandingOf(session) is not { Position: var standing } standingMember)
        {
            logger.LogWarning(
                "Set user area {ConnectionId}: no published session, ignoring {TownId}:{AreaId}",
                context.Connection.ConnectionId,
                message.TownId,
                message.AreaId);
            return false;
        }

        // Refused rather than clamped. The byte the entry acknowledgement carries is a lookup key
        // the client dereferences without a null check, so storing a town the content does not
        // declare would turn this step into a crash on the next login instead of here.
        if (!await towns.DeclaresAreaAsync(message.TownId, message.AreaId, cancellationToken)
                .ConfigureAwait(false))
        {
            logger.LogWarning(
                "Set user area {ConnectionId}: content declares no town {TownId} area {AreaId}, "
                    + "staying at {CurrentTown}:{CurrentArea}",
                context.Connection.ConnectionId,
                message.TownId,
                message.AreaId,
                standing.TownId,
                standing.AreaId);
            return false;
        }

        var channel = await channels
            .ResolveAsync(context.Connection.ListenerPort, cancellationToken)
            .ConfigureAwait(false);
        if (!await towns.CanEnterTownAsync(channel, message.TownId, cancellationToken)
                .ConfigureAwait(false))
        {
            logger.LogWarning(
                "Set user area {ConnectionId}: channel refuses town {TownId}",
                context.Connection.ConnectionId,
                message.TownId);
            await TownMovementProjection.TownRefuseTownChangeAsync(outbox,
                context.Connection.ConnectionId, session, result, standing,
                channel.Kind is Dfo.Server.Data.Channel.ChannelEntryKind.SaintHorn
                    ? "请切换频道离开圣者之鸣号。"
                    : channel.IsTransient
                        ? "请切换频道离开当前专属区域。"
                        : message.TownId == 17
                            ? "请切换到圣者之鸣号频道后进入。"
                            : "请切换到对应的专属频道后进入。", cancellationToken).ConfigureAwait(false);
            return false;
        }

        if (await transit.RefuseCrossingAsync(session, standing, message.TownId, message.AreaId, cancellationToken)
                .ConfigureAwait(false) is { } refusal)
        {
            await TownMovementProjection.TownRefuseTownChangeAsync(outbox, context.Connection.ConnectionId, session, result, standing,
                refusal switch
                {
                    TownCrossingRefusal.CoupleRoomEntry => "请由已婚角色通过赛丽亚房间的婚房入口进入。",
                    TownCrossingRefusal.CoupleRoomExit => "请从婚房出口返回原来的城镇。",
                    TownCrossingRefusal.GuildHallEntry => "请由公会成员通过赛丽亚房间进入公会基地。",
                    TownCrossingRefusal.GuildHallExit => "请从公会基地出口返回赛丽亚房间。",
                    TownCrossingRefusal.RoundTableEntry => "圆桌活动开放期间，请先完成赛丽亚房间梅林的引导任务。",
                    TownCrossingRefusal.ThreeKingdomsCampEntry => "活动开放时，50级及以上角色可从赛丽亚房间进入三国营地。",
                    TownCrossingRefusal.KronosClosed => "众神之墓活动尚未开放。",
                    TownCrossingRefusal.AdventurerTrainingEntry => "活动开放时，请由符合等级要求的角色从赛丽亚房间的「我的幸福小家」进入。",
                    _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, null),
                }, cancellationToken).ConfigureAwait(false);
            return false;
        }
        var sharesTownPresence = await towns
            .SharesTownPresenceAsync(message.TownId, message.AreaId, cancellationToken)
            .ConfigureAwait(false);
        if (!await marriage.CanCrossAsync(session, channel.ChannelId,
                message.TownId, message.AreaId, cancellationToken).ConfigureAwait(false))
        {
            await TownMovementProjection.TownRefuseTownChangeAsync(outbox, context.Connection.ConnectionId, session, result, standing,
                "请通过自己的婚礼预约进入教堂。", cancellationToken).ConfigureAwait(false);
            return false;
        }
        if (!await marriage.CanLeaveAsync(session, message.TownId, message.AreaId, cancellationToken).ConfigureAwait(false))
        {
            await TownMovementProjection.TownRefuseTownChangeAsync(outbox, context.Connection.ConnectionId, session, result, standing,
                "婚礼即将开始，请留在礼堂等待仪式。", cancellationToken).ConfigureAwait(false);
            return false;
        }
        // Persist accepted area crossings before publishing memory state or client projections.
        // A failed write leaves the old town intact; transient channels retain the home position.
        // The activity house and town share one departure point kept in the saved town position.
        if (!channel.IsTransient && message.TownId != IAdventurerTrainingDomainService.ActivityTown
            && (standing.TownId != message.TownId || standing.AreaId != message.AreaId))
        {
            var destination = standing with
            {
                TownId = message.TownId, AreaId = message.AreaId, X = message.X, Y = message.Y,
            };
            await PersistAsync(execution, session, transit.StoredPositionAfter(standing, destination), cancellationToken)
                .ConfigureAwait(false);
        }
        var weddingAppearance = marriage is null ? null : await marriage.AppearanceAsync(session, cancellationToken).ConfigureAwait(false);
        var crossing = await transit.CrossAsync(session, channel.ChannelId, message.TownId, message.AreaId,
            message.X, message.Y, sharesTownPresence, cancellationToken).ConfigureAwait(false);
        if (crossing is { Kind: not TownAreaMembershipChangeKind.Unchanged } && publicUpgradeRooms.Enabled)
            await publicUpgrade.SweepAsync(publicUpgradeRooms.RemoveDeparted(), [], cancellationToken).ConfigureAwait(false);
        DateTimeOffset? activityArrivalAt = crossing is not null && !channel.IsTransient
            && (standing.TownId != message.TownId || standing.AreaId != message.AreaId) ? clock.GetUtcNow() : null;
        var beforeArea = activityArrivalAt is { } at
            ? (await eventFrames.ComposeAsync(new ManagedEventClientContext.TownAreaEntering(session, at,
                message.TownId, message.AreaId), cancellationToken).ConfigureAwait(false)).At(ManagedEventClientAnchor.BeforeTownAreaArrival)
            : [];
        if (crossing is null || !await TownMovementProjection.TownProjectTransferAsync(sessions, townAreas, projections,
                new PartyTownProjectionDelivery(parties, townAreas, sessions, projections, projectionState), currentViews, housing, outbox,
                context.Connection.ConnectionId, session, result, standingMember, cancellationToken,
                crossing.ClosedExpertStore, beforeArea: beforeArea).ConfigureAwait(false))
        {
            logger.LogWarning(
                "Set user area {ConnectionId}: area membership generation changed while moving",
                context.Connection.ConnectionId);
            return false;
        }

        if (activityArrivalAt is { } arrivedAt)
            await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
                new TownAreaEntered(message.TownId, message.AreaId, arrivedAt), cancellationToken).ConfigureAwait(false);

        if (weddingAppearance is not null
            && (message.TownId != weddingAppearance.Room.TownId || message.AreaId != weddingAppearance.Room.AreaId)
            && await marriage!.WeddingPhaseAsync(weddingAppearance.Room.CeremonyId, cancellationToken).ConfigureAwait(false)
                != Dfo.Server.Data.Marriage.MarriageWeddingPhase.Preparing)
            await outbox.RegisterSessionExplicitAsync(session, new([new WeddingAvatarNotification(weddingAppearance, true)], []), cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Set user area {ConnectionId} user={WireUserId}: {FromTown}:{FromArea} -> "
                + "{ToTown}:{ToArea} pos=({X},{Y})",
            context.Connection.ConnectionId,
            session.WireUserId,
            standing.TownId,
            standing.AreaId,
            message.TownId,
            message.AreaId,
            message.X,
            message.Y);

        return true;
    }
    private ValueTask<bool> PersistAsync(CommandExecutionContext context, SelectedSessionIdentity session, CharacterPositionState position, CancellationToken token) =>
        units.WriteAsync(context, new("SetUserArea.Position", []), async (_, ct) =>
        { await persistence.PersistAsync(session.AccountId, session.CharacterId, position, ct).ConfigureAwait(false); return true; }, token);
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameSetUserPositionCommand command, CancellationToken token)
    {
        var session = sessions.FindByConnection(command.Dispatch.Connection.ConnectionId);
        if (session is null || !sessions.IsInWorld(session) || onlineCharacters.StandingOf(session) is null)
        {
            logger.LogDebug("Set user position {ConnectionId}: no published session, ignoring ({X},{Y})",
                command.Dispatch.Connection.ConnectionId, command.Input.X, command.Input.Y);
            return false;
        }
        var input = command.Input;
        var previous = onlineCharacters.StandingOf(session);
        var movement = previous is null ? null : onlineCharacters.StepTo(session, input.X, input.Y, input.Direction);
        var accepted = await TownMovementProjection.TownProjectMoveAsync(sessions, townAreas, projections, outbox,
            command.Dispatch.Connection.ConnectionId, session, previous, movement, input.X, input.Y, input.Direction,
            input.Trailer, token).ConfigureAwait(false);
        // The first position report comes after the A21 client has built the town and its own character.
        // An EXP notification during selection can be interpreted as an experience change by that client.
        if (accepted && sessions.IsInWorld(session) && townReadiness.TryConfirmInitialTownPosition(session))
            await SendInitialGrowthCapsuleAsync(session, token).ConfigureAwait(false);
        return accepted;
    }

    private async ValueTask SendInitialGrowthCapsuleAsync(SelectedSessionIdentity session, CancellationToken token)
    {
        var character = characters.Get(session.CharacterId);
        if (await character.ProgressAsync(token).ConfigureAwait(false) is not { } progress
            || await growthCapsules.ReadAsync(session.AccountId, progress.Level, token).ConfigureAwait(false) is not { } gauge
            || await character.RemainingSkillPointsAsync(token).ConfigureAwait(false) is not { } points)
            return;

        var standing = await honor.ReadAsync(session.AccountId, token).ConfigureAwait(false);
        await outbox.RegisterSessionNotiAsync(session, new ExperienceNotification(progress.Level, progress.Experience,
            points, standing, ExperienceBonusLines.None, GrowthCapsuleExperience: gauge), token).ConfigureAwait(false);
    }
}
