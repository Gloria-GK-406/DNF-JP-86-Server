using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Events.Features.HotTime;

/// <summary>Burning counts ordinary dungeon spending; each completed stage gives part of it back.</summary>
internal sealed class HotTimeFatigue(HotTimeProgressService progress) : IFatigueSpendParticipant
{
    public async ValueTask<int> RestoreAsync(CharacterFatigueCharge charge, int spent, DateTimeOffset at, CancellationToken ct) =>
        charge.InOrdinaryDungeon ? await progress.AdvanceAsync(charge.Character, spent, at, ct).ConfigureAwait(false) : 0;

    public ValueTask<ushort?> ReadBurnProgressAsync(CharacterId character, DateTimeOffset at, CancellationToken ct) =>
        progress.ReadNativeConsumedAsync(character, at, ct);
}
