using System.Collections.Immutable;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Characters;

public sealed record KnightShieldEditResult(bool Accepted, ImmutableArray<int> Slots)
{
    public static KnightShieldEditResult Unavailable { get; } = new(false, []);
}

public abstract record KnightShieldSlotEdit
{
    public sealed record Equip(int Slot, int ItemId) : KnightShieldSlotEdit;
    public sealed record Clear(int Slot) : KnightShieldSlotEdit;
    public sealed record Swap(int Source, int Destination) : KnightShieldSlotEdit;
}

/// <remarks>Edits require the current in-world actor as an exact participant of the caller's write unit.</remarks>
public interface IKnightShieldDeckDomainService
{
    ValueTask<bool> HasEquippedShieldAsync(CharacterId characterId, CancellationToken cancellationToken);

    ValueTask<KnightShieldEditResult> SaveAsync(SelectedSessionIdentity actor, ImmutableArray<int> slots,
        CancellationToken cancellationToken);

    ValueTask<KnightShieldEditResult> EditAsync(SelectedSessionIdentity actor, KnightShieldSlotEdit edit,
        CancellationToken cancellationToken);
}
