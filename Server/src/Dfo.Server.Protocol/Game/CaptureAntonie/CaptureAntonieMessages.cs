using System.Buffers.Binary;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.CaptureAntonie;

internal sealed record CaptureAntonieStarted(int MonsterCode) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameCaptureAntonieStarted;
}

internal sealed record CaptureAntonieProgress(byte CardState, byte Result, byte RewardRow) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameCaptureAntonieResult;

    internal static CaptureAntonieProgress Captured { get; } = new(2, 0, 0);

    internal static CaptureAntonieProgress Settled(CaptureAntonieResult result) =>
        new(result.Captured ? (byte)2 : (byte)1, result.Succeeded ? (byte)2 : (byte)1,
            result.Succeeded ? result.RewardRow : (byte)0);
}

internal sealed class CaptureAntonieStartedEncoder : GameNotiMessageEncoder<CaptureAntonieStarted>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CaptureAntonieStarted message)
    {
        var body = new byte[5];
        body[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1), message.MonsterCode);
        return OnePayload(message, body);
    }
}

internal sealed class CaptureAntonieProgressEncoder : GameNotiMessageEncoder<CaptureAntonieProgress>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CaptureAntonieProgress message) =>
        OnePayload(message, new byte[] { 1, message.CardState, message.Result, message.RewardRow });
}

internal static class CaptureAntonieRegistration
{
    internal static void AddCaptureAntonieSlice(this IServiceCollection services)
    {
        services.AddGameNotiMessageEncoder<CaptureAntonieStarted, CaptureAntonieStartedEncoder>();
        services.AddGameNotiMessageEncoder<CaptureAntonieProgress, CaptureAntonieProgressEncoder>();
    }
}
