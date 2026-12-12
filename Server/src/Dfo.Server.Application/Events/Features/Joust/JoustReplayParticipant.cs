using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Events;

/// <summary>A replay after a committed bet redraws the joust board as it stands now.</summary>
internal sealed class JoustReplayParticipant(IJoustProjectionDomainService joust) : IManagedEventReplayParticipant
{
    public async ValueTask<ManagedEventReplayState?> ReadAsync(CharacterId character, DateTimeOffset at, CancellationToken ct) =>
        new JoustReplayState(await joust.ReadAsync(character, at, ct).ConfigureAwait(false));
}
