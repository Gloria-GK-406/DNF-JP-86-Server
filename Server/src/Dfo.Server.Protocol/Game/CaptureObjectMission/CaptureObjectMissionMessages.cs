using System.Buffers.Binary;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.CaptureObjectMission;

internal sealed record CaptureObjectMissionStarted(int MonsterCode) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameMissionCaptureObjectStart;
}

internal sealed record CaptureObjectMissionProgress(byte CardState, byte Result, byte RewardRow) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameMissionCaptureObjectResult;

    internal static CaptureObjectMissionProgress Captured { get; } = new(2, 0, 0);

    internal static CaptureObjectMissionProgress Settled(CaptureObjectMissionResult result) =>
        new(result.Captured ? (byte)2 : (byte)1, result.Succeeded ? (byte)2 : (byte)1,
            result.Succeeded ? result.RewardRow : (byte)0);
}

internal sealed class CaptureObjectMissionStartedEncoder : GameNotiMessageEncoder<CaptureObjectMissionStarted>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CaptureObjectMissionStarted message)
    {
        var body = new byte[5];
        body[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1), message.MonsterCode);
        return OnePayload(message, body);
    }
}

internal sealed class CaptureObjectMissionProgressEncoder : GameNotiMessageEncoder<CaptureObjectMissionProgress>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CaptureObjectMissionProgress message) =>
        OnePayload(message, new byte[] { 1, message.CardState, message.Result, message.RewardRow });
}

internal static class CaptureObjectMissionRegistration
{
    internal static void AddCaptureObjectMissionSlice(this IServiceCollection services)
    {
        services.AddGameNotiMessageEncoder<CaptureObjectMissionStarted, CaptureObjectMissionStartedEncoder>();
        services.AddGameNotiMessageEncoder<CaptureObjectMissionProgress, CaptureObjectMissionProgressEncoder>();
    }
}
