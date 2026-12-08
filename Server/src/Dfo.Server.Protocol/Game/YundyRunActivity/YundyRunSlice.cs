using System.Buffers.Binary;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.YundyRunActivity;

internal sealed record YundyRunRequest(GameMessageMetadata Metadata, YundyRunReport Report) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameYundyRunReport;
}

internal sealed class YundyRunDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 13 || body[12] is < 1 or > 3)
            return null;
        return new YundyRunRequest(metadata, new((YundyRunReportKind)body[12],
            BinaryPrimitives.ReadUInt32LittleEndian(body), BinaryPrimitives.ReadUInt32LittleEndian(body[4..]),
            BinaryPrimitives.ReadUInt32LittleEndian(body[8..])));
    }
}

internal sealed record GameYundyRunCommand(NetworkDispatchContext Dispatch, YundyRunRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class YundyRunHandler(ICommandBus commands) : ClientMessageHandler<YundyRunRequest>,
    IProtocolCommandMessageHandler<GameYundyRunCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, YundyRunRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameYundyRunCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class YundyRunCommandHandler(ISelectedSessionDomainService sessions, ICommandWorkUnits units,
    IYundyRunDomainService activity, IGameCommandOutbox outbox) : ICommandHandler<GameYundyRunCommand, bool>
{
    private sealed record ReportOutcome(YundyRunResult? Result);

    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameYundyRunCommand command, CancellationToken ct)
    {
        if (GameRequestFreshness.IsStale(command.Input.Metadata)
            || sessions.FindByConnection(command.Dispatch.Connection.ConnectionId) is not { } session
            || !sessions.IsInWorld(session) || command.Input.Report.Kind == YundyRunReportKind.Signal)
            return false;
        var outcome = await units.WriteAsync(execution, new("yundy-run.report",
            [new(session, command.Dispatch.Connection, command.Input.Metadata)]),
            async (_, token) => new ReportOutcome(await activity.ReportAsync(session, command.Input.Report, token).ConfigureAwait(false)),
            ct).ConfigureAwait(false);
        if (outcome.Result is not { } result)
            return true;

        var status = result.Finished ? "到达终点" : "本次挑战结束";
        var seconds = (int)result.Duration.TotalSeconds;
        var reward = result.Awarded > 0 ? $"，已发放 {result.Awarded} 枚碎片" : "";
        if (result.Mailed > 0)
            reward += $"（其中 {result.Mailed} 枚请查收邮件）";
        await outbox.RegisterSessionNotiAsync(session,
            new GameServerNoticeMessage($"勇士酷跑：{status}，收集 {result.Collected} 枚碎片，耗时 {seconds} 秒{reward}。",
                GameServerNoticeModes.ChatLine),
            ct).ConfigureAwait(false);
        return true;
    }
}

internal static class YundyRunRegistration
{
    internal static void AddYundyRunSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<YundyRunDecoder>(ClientMessageType.GameYundyRunReport);
        services.AddGameNotiMessageEncoder<YundyRunRemainingEntries, YundyRunRemainingEntriesEncoder>();
        services.AddManagedEventClientParticipant<YundyRunClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterSchedules, 65),
            new(ManagedEventClientAnchor.RefreshTail, 65),
            new(ManagedEventClientAnchor.AfterTownReturn, 65),
            new(ManagedEventClientAnchor.AfterTownAreaArrival, 65));
        services.AddProtocolCommandHandler<GameYundyRunCommand, bool, YundyRunCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameYundyRunReport, typeof(YundyRunRequest)));
        services.RegisterProtocolMessageHandler<YundyRunHandler, YundyRunRequest, GameYundyRunCommand>(ClientMessageType.GameYundyRunReport);
    }
}
