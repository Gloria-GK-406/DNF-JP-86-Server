using System.Buffers.Binary;
using System.Collections.Immutable;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Protocol.Game.AvatarConversion;

internal sealed record AvatarConversionRequestBody(ushort Mode,
    ImmutableArray<AvatarConversionMaterial> Materials, ushort Ability)
{
    internal static AvatarConversionRequestBody? Decode(ReadOnlySpan<byte> body)
    {
        if (body.Length < sizeof(ushort)) return null;
        var mode = BinaryPrimitives.ReadUInt16LittleEndian(body);
        var count = mode switch { 0 => 6, 1 => 1, _ => 0 };
        const int materialSize = sizeof(ushort) + sizeof(int);
        if (count == 0 || body.Length != 2 * sizeof(ushort) + count * materialSize) return null;

        var materials = ImmutableArray.CreateBuilder<AvatarConversionMaterial>(count);
        var usedSlots = new HashSet<BusinessSlot>();
        try
        {
            for (var index = 0; index < count; index++)
            {
                var row = body.Slice(sizeof(ushort) + materialSize * index, materialSize);
                var indexOnWire = BinaryPrimitives.ReadUInt16LittleEndian(row);
                var template = BinaryPrimitives.ReadInt32LittleEndian(row[sizeof(ushort)..]);
                if (template <= 0) return null;
                var slot = A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Avatar, indexOnWire));
                if (!usedSlots.Add(slot)) return null;
                materials.Add(new(slot, template));
            }
        }
        catch (InventorySlotMappingException)
        {
            return null;
        }

        return new(mode, materials.MoveToImmutable(), BinaryPrimitives.ReadUInt16LittleEndian(body[^sizeof(ushort)..]));
    }
}

internal readonly record struct AvatarConversionMaterial(BusinessSlot Slot, int TemplateId);
