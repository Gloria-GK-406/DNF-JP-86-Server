using System.Collections.Immutable;
using Dfo.Server.Data.World;

namespace Dfo.Server.Data.Inventory;

public readonly record struct AvatarConversionMaterial(BusinessSlot Slot, int TemplateId);

public sealed record AvatarConversionInput(ushort Mode, ImmutableArray<AvatarConversionMaterial> Materials, ushort Ability)
{
    public static int MaterialCount(ushort mode) => mode switch { 0 => 6, 1 => 1, _ => 0 };
}

public enum AvatarConversionRejection
{
    None, InvalidRequest, NoSession, InvalidMaterial, Locked, InvalidAbility, UnsupportedContent, NoRoom, StorageFailure,
}

public sealed record AvatarConversionReceipt(SelectedSessionIdentity Session,
    ImmutableArray<BusinessSlot> Consumed, BusinessSlot Destination, ItemSnapshot Output, DateTimeOffset At);

public sealed record AvatarConversionResult(AvatarConversionRejection Rejection, AvatarConversionReceipt? Receipt = null);
