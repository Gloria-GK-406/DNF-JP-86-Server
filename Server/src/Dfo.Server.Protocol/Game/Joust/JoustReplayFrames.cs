using Dfo.Server.Abstractions.Events;
using Dfo.Server.Protocol.Game.ManagedEvents;

namespace Dfo.Server.Protocol.Game.Joust;

/// <summary>A replay redraws the board with the same frames as a query, without the native announcement.</summary>
internal sealed class JoustReplayFrames : ManagedEventReplayStateFrames<JoustReplayState>
{
    protected override IEnumerable<IGameServerMessage> Compose(JoustReplayState state) => JoustPayloadCodec.Snapshot(state.State);
}
