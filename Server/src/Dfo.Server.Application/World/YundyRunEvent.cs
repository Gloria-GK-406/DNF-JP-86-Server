using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class YundyRunEvent(YundyRunOptions options) : IManagedEventDeclaration, IManagedEventActivationCheck
{
    public static ManagedEventDefinition Definition { get; } = new(2504, "yundy-run",
        new(0, "initial", false, "勇士酷跑", "勇士酷跑", "在赛丽亚房间找川师兄兑换奖励。附近聊天输入 !yundyrun 开始挑战。",
            "", "", null, null), SupportsNewSeason: false);

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        ValueTask.FromResult(new ManagedEventAvailability(options.Enabled ? null : "此服务端未启用勇士酷跑。"));
}
