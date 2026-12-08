using System.Globalization;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.TerraRace;

internal sealed record TerraRaceRankRequest(GameMessageMetadata Metadata, bool EmptyBody) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameTerraRaceRank;
}

internal sealed class TerraRaceRankDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new TerraRaceRankRequest(metadata, body.IsEmpty);
}

internal sealed record TerraRaceRankNotice(TerraRaceBoard? Board) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameTerraRaceRank;
}

internal sealed class TerraRaceRankEncoder : GameNotiMessageEncoder<TerraRaceRankNotice>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(TerraRaceRankNotice message)
    {
        var leaders = message.Board?.Leaders ?? [];
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        // A21 reads two counted blocks. The candidate maps their fields to server standings;
        // the adjacent chat notice is the readable source for names and personal rank.
        var podium = Math.Min(3, leaders.Count);
        writer.Write((byte)podium);
        foreach (var row in leaders.Take(podium))
        {
            writer.Write(checked((byte)row.Rank));
            writer.Write(checked((uint)row.Milliseconds));
        }
        writer.Write(checked((byte)leaders.Count));
        foreach (var row in leaders)
        {
            writer.Write(checked((byte)row.Rank));
            writer.Write(checked((uint)row.Character.Value));
            writer.Write(checked((uint)row.Milliseconds));
        }
        return OnePayload(message, stream.ToArray());
    }
}

internal sealed record TerraRaceEntranceNotice(bool Open) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => GameWireKey.TypeOf(ServerMessageType.GameTerraRaceEntrance);
    internal override byte[] EncodeBody() => [Open ? (byte)1 : (byte)0];
}

internal sealed class TerraRaceClientParticipant(ITerraRaceDomainService race) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        var anchor = context switch
        {
            ManagedEventClientContext.Entry => ManagedEventClientAnchor.EntryAfterSchedules,
            ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged { EventId: ITerraRaceDomainService.EventId }
                or EventRefreshReason.EventSignal { EventId: ITerraRaceDomainService.EventId } } => ManagedEventClientAnchor.RefreshAfterSchedules,
            ManagedEventClientContext.TownReturn { OwnState: true } => ManagedEventClientAnchor.AfterTownReturn,
            ManagedEventClientContext.TownAreaArrival => ManagedEventClientAnchor.AfterTownAreaArrival,
            _ => (ManagedEventClientAnchor?)null,
        };
        if (anchor is null) return [];

        var open = await race.IsOpenAsync(context.At, ct).ConfigureAwait(false);
        if (!open && context is not ManagedEventClientContext.Refresh
            { Reason: EventRefreshReason.ManagedEventChanged { EventId: ITerraRaceDomainService.EventId } }) return [];

        var count = open
            ? await race.ReadRemainingEntriesAsync(context.Session.AccountId, context.At, ct).ConfigureAwait(false)
            : (byte)0;
        List<IGameServerMessage> messages = [
            new AccountDungeonRemainingEntries(ITerraRaceDomainService.DungeonId, count),
            new DungeonRemainingEntriesMessage(ITerraRaceDomainService.DungeonId, count),
        ];
        if (context.Moment is ManagedEventClientMoment.Entry or ManagedEventClientMoment.Refresh)
            messages.Add(new TerraRaceEntranceNotice(open));
        return [new(anchor.Value, messages)];
    }
}

internal sealed record GameTerraRaceRankCommand(NetworkDispatchContext Dispatch, TerraRaceRankRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class TerraRaceRankHandler(ICommandBus commands)
    : ClientMessageHandler<TerraRaceRankRequest>, IProtocolCommandMessageHandler<GameTerraRaceRankCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, TerraRaceRankRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameTerraRaceRankCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GameTerraRaceRankCommandHandler(ISelectedSessionDomainService sessions, ITerraRaceDomainService race,
    ICommandWorkUnits units, IGameCommandOutbox outbox) : ICommandHandler<GameTerraRaceRankCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameTerraRaceRankCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (!command.Input.EmptyBody || GameRequestFreshness.IsStale(command.Input.Metadata)
            || !sessions.TryGetInWorld(connection.ConnectionId, out var session))
            return false;

        var recipient = new SelectedSessionRecipient(session, connection, command.Input.Metadata);
        var notice = await units.ReadOnlyAsync(execution, new("terra-race-ranking", [recipient]),
            async token => new TerraRaceRankNotice(await race.QueryAsync(session.CharacterId, token).ConfigureAwait(false)),
            ct).ConfigureAwait(false);
        await outbox.RegisterBatchAsync(connection, TerraRaceProjection.Board(notice), ct).ConfigureAwait(false);
        return true;
    }
}

internal static class TerraRaceProjection
{
    internal static IReadOnlyList<IGameServerMessage> Board(TerraRaceRankNotice notice)
    {
        if (notice.Board is not { } board) return [notice];
        var leaders = board.Leaders.Count == 0 ? "暂无成绩" :
            string.Join(" / ", board.Leaders.Select(row => $"{row.Rank}. {row.Name} {Seconds(row.Milliseconds)}"));
        var personal = board.Personal is { } own ? $"个人最佳 第 {own.Rank} 名 {Seconds(own.Milliseconds)}" : "尚无个人成绩";
        return [notice, Chat($"泰拉遗迹竞速 {leaders}。{personal}。")];
    }

    internal static IReadOnlyList<IGameServerMessage> Result(TerraRaceResult result) => result.Board is null
        ? [Chat($"泰拉遗迹竞速 {Seconds(result.Milliseconds)}，超过限时，本局未入榜。")]
        : [Chat($"泰拉遗迹竞速 本局 {Seconds(result.Milliseconds)}。{(result.RewardMailed ? "本期首通奖励已寄出。" : "")}"),
            .. Board(new(result.Board))];

    private static string Seconds(int milliseconds) => (milliseconds / 1000m).ToString("0.000", CultureInfo.InvariantCulture) + " 秒";

    private static GameServerNoticeMessage Chat(string text) => new(text, GameServerNoticeModes.ChatLine);
}

internal static class TerraRaceRegistration
{
    internal static void AddTerraRaceSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<TerraRaceRankDecoder>(ClientMessageType.GameTerraRaceRank);
        services.AddProtocolCommandHandler<GameTerraRaceRankCommand, bool, GameTerraRaceRankCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameTerraRaceRank, typeof(TerraRaceRankRequest)));
        services.RegisterProtocolMessageHandler<TerraRaceRankHandler, TerraRaceRankRequest, GameTerraRaceRankCommand>(
            ClientMessageType.GameTerraRaceRank);
        services.AddGameNotiMessageEncoder<TerraRaceRankNotice, TerraRaceRankEncoder>();
        services.AddGameNotiMessageEncoder<TerraRaceEntranceNotice, GameNotiStateSynchronizationEncoder<TerraRaceEntranceNotice>>();
        services.AddManagedEventClientParticipant<TerraRaceClientParticipant>(new(ManagedEventClientAnchor.EntryAfterSchedules, 20),
            new(ManagedEventClientAnchor.RefreshAfterSchedules, 20),
            new(ManagedEventClientAnchor.AfterTownReturn, 18),
            new(ManagedEventClientAnchor.AfterTownAreaArrival, 18));
    }
}
