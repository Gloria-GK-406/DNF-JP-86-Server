using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.SessionDeparture;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.StreetAssault;

internal sealed record StreetAssaultReport(GameMessageMetadata Metadata, ClientMessageType MessageType,
    bool Valid, byte AttackerSeat, byte? HealthPercent) : IClientNetworkMessage;

internal abstract class StreetAssaultReportDecoder(ClientMessageType type, int length) : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        var valid = body.Length == length;
        var attackerSeat = valid && type == ClientMessageType.GameStreetAssaultDeath ? body[0] : byte.MaxValue;
        byte? health = valid && type == ClientMessageType.GameStreetAssaultHealth
            && BinaryPrimitives.ReadUInt32LittleEndian(body) <= 100 ? body[0] : null;
        return new StreetAssaultReport(metadata, type, valid, attackerSeat, health);
    }
}

internal sealed class StreetAssaultLoadDecoder() : StreetAssaultReportDecoder(ClientMessageType.GameStreetAssaultLoad, 0);
internal sealed class StreetAssaultDeathDecoder() : StreetAssaultReportDecoder(ClientMessageType.GameStreetAssaultDeath, 17);
internal sealed class StreetAssaultHealthDecoder() : StreetAssaultReportDecoder(ClientMessageType.GameStreetAssaultHealth, 4);
internal sealed class StreetAssaultLeaveDecoder() : StreetAssaultReportDecoder(ClientMessageType.GameStreetAssaultLeave, 0);
internal sealed class StreetAssaultReturnedDecoder() : StreetAssaultReportDecoder(ClientMessageType.GameStreetAssaultReturned, 0);

internal sealed record GameStreetAssaultCommand(NetworkDispatchContext Dispatch, StreetAssaultReport Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class StreetAssaultReportHandler(ICommandBus commands)
    : ClientMessageHandler<StreetAssaultReport>, IProtocolCommandMessageHandler<GameStreetAssaultCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, StreetAssaultReport message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameStreetAssaultCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GameStreetAssaultCommandHandler(ISelectedSessionDomainService sessions,
    IStreetAssaultBattleDomainService battles, ICommandWorkUnits units, StreetAssaultBattleProjection projection,
    ILogger<GameStreetAssaultCommandHandler> logger) : ICommandHandler<GameStreetAssaultCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameStreetAssaultCommand command, CancellationToken ct)
    {
        var report = command.Input;
        var connection = command.Dispatch.Connection;
        if (!battles.Enabled || !report.Valid || GameRequestFreshness.IsStale(report.Metadata)
            || !sessions.TryGetInWorld(connection.ConnectionId, out var actor)) return false;

        if (report.MessageType == ClientMessageType.GameStreetAssaultReturned)
        {
            logger.LogInformation("Street assault return loading report for uid={Actor}", actor.WireUserId);
            return await projection.ShowResultAsync(actor, ct).ConfigureAwait(false);
        }
        if (battles.Find(actor) is not { } battle) return false;
        if (report.MessageType == ClientMessageType.GameStreetAssaultHealth)
            return report.HealthPercent is { } percent
                && await projection.HealthReportedAsync(battle, actor, percent, ct).ConfigureAwait(false);

        var change = await units.WriteAsync(execution, new("street-assault-report", [new(actor, connection, report.Metadata)]),
            (_, _) => ValueTask.FromResult(Advance(report, actor)), ct).ConfigureAwait(false);
        if (change.Load is { } load)
            await projection.LoadedAsync(load, actor, ct).ConfigureAwait(false);
        if (change.Finish is { } finish)
            await projection.FinishedAsync(finish, ct).ConfigureAwait(false);
        return change.Load is not null || change.Finish is not null;
    }

    private (StreetAssaultBattleLoad? Load, StreetAssaultBattleFinish? Finish) Advance(StreetAssaultReport report,
        SelectedSessionIdentity actor) => report.MessageType switch
    {
        ClientMessageType.GameStreetAssaultLoad => (battles.ReportLoad(actor), null),
        ClientMessageType.GameStreetAssaultDeath => (null, battles.ReportDeath(actor, report.AttackerSeat)),
        ClientMessageType.GameStreetAssaultLeave => (null, battles.Leave(actor)),
        _ => default,
    };
}

/// <summary>Ends the battles whose loading or fighting time ran out and retries the town returns that failed.</summary>
/// <remarks>
/// A battle whose fighter's session left was ended in the departure; one still found here with a fighter out of the
/// world is one whose departure step failed or whose town return is being retried.
/// </remarks>
internal sealed class StreetAssaultBattleExpiryTask(IStreetAssaultBattleDomainService battles,
    ICommandWorkUnits units, StreetAssaultBattleProjection projection, StreetAssaultTownFlags flags) : IScheduledGameplayTask
{
    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext execution,
        ScheduledTaskContext scheduled, CancellationToken ct)
    {
        foreach (var battle in battles.Due())
        {
            var (_, finish) = await units.WriteAsync(execution, new("street-assault-expire", []),
                (_, _) => ValueTask.FromResult((battle.Id, battles.Expire(battle))), ct).ConfigureAwait(false);
            if (finish is not null) await projection.FinishedAsync(finish, ct).ConfigureAwait(false);
        }
        await flags.RefreshAsync(ct).ConfigureAwait(false);
        await projection.ShowDueResultsAsync(ct).ConfigureAwait(false);
        return ScheduledTaskBusinessResult.Success;
    }
}

/// <summary>A battle a fighter's departure ended is projected as every other end: the fighter left behind is shown back in town.</summary>
internal sealed class StreetAssaultBattleDepartureNoticeProjection(StreetAssaultBattleProjection projection)
    : SessionDepartureNoticeProjection<StreetAssaultBattleDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.General;

    protected override async ValueTask ProjectAsync(IReadOnlyList<StreetAssaultBattleDepartureNotice> notices,
        CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
            await projection.FinishedAsync(notice.Finish, cancellationToken).ConfigureAwait(false);
    }
}
