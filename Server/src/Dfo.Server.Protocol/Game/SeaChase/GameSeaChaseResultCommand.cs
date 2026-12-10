using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.SeaChase;

internal sealed record GameSeaChaseResultCommand(NetworkDispatchContext Dispatch, SeaChaseResultReport Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class SeaChaseResultEncoder : GameCmdMessageEncoder<SeaChaseResultAccepted>
{
    // A21 reads one byte after success and discards it. Zero is a compatibility value.
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(SeaChaseResultAccepted message) =>
        OnePayload(message, GameCmdEnvelope.Accept([0]));
}
