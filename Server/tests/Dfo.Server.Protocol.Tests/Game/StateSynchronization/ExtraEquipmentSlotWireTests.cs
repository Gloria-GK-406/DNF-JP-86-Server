using System.Buffers.Binary;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Tests.Game.StateSynchronization;

/// <summary>
/// Where USERINFO subtype 1 carries the opened extra equipment slots (#308).
/// </summary>
/// <remarks>
/// A21 VA 013E6370 reads the length-prefixed 88-byte stat block, then the slot byte on its own,
/// then the equipment count. The block starts at body offset 28 (subtype, version, routing id,
/// thirteen reserved bytes, character id, experience, block length), so the slot byte is at 116.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class ExtraEquipmentSlotWireTests
{
    private const int BlockLengthOffset = 24;
    private const int BlockOffset = 28;
    private const int BlockLength = 88;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Subtype_one_carries_the_slot_byte_right_after_the_stat_block(int slots)
    {
        var source = SelectCharacter.SelectCharacterPayloadTestData.CreateComplete();
        var publicState = source.CharacterEntry.Public with
        {
            Extras = source.CharacterEntry.Public.Extras with { ExtraEquipmentSlotState = slots },
        };
        var core = StackableItemCore.Create(8, 42609, 1234);
        var body = StateSynchronizationPayloadCodec.EncodeExtendedUserState(source.Character,
            publicState, source.CharacterEntry.Skills,
            [new(new(987), 3, core, new(0, 321, new byte[30], 17, 29, 0))],
            new DateTimeOffset(2026, 11, 11, 12, 0, 0, TimeSpan.Zero));

        Assert.Equal(BlockLength, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(BlockLengthOffset)));
        // The block closes with u32 100 and two zero bytes; the slot byte is never inside it.
        Assert.Equal(100u, BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(BlockOffset + BlockLength - 6)));
        Assert.Equal(0, body[BlockOffset + BlockLength - 2]);
        Assert.Equal(0, body[BlockOffset + BlockLength - 1]);
        Assert.Equal(slots, body[BlockOffset + BlockLength]);
        Assert.Equal(1, body[BlockOffset + BlockLength + 1]);
        Assert.Equal(3, body[BlockOffset + BlockLength + 2]);
    }

    [Theory]
    [InlineData(12, 113370008, null, null, 113370008)]
    [InlineData(12, 113370008, 113370029, null, 113370029)]
    [InlineData(12, 0, null, null, null)]
    [InlineData(12, 113370008, null, (ushort)7, null)]
    [InlineData(0, 113370008, null, null, null)]
    public void Owner_equipment_projects_the_main_shield_into_an_empty_support_slot(
        byte job, int deckMain, int? physicalItem, ushort? routingId, int? projectedItem)
    {
        var source = SelectCharacter.SelectCharacterPayloadTestData.CreateComplete();
        var character = source.Character with { Identity = source.Character.Identity with { Job = job } };
        var skills = source.CharacterEntry.Skills with { KnightShieldDeck = [deckMain, 113370004, 0, 0, 0] };
        InventoryItemState[] equipment = physicalItem is { } item
            ? [new(new(987), 24, StackableItemCore.Create(1, item, 321))]
            : [];
        var body = StateSynchronizationPayloadCodec.EncodeExtendedUserState(character, source.CharacterEntry.Public,
            skills, equipment, source.World.PreparedAt, routingId);

        const int countOffset = BlockOffset + BlockLength + 1;
        Assert.Equal(projectedItem.HasValue ? 1 : 0, body[countOffset]);
        if (projectedItem is null) return;
        Assert.Equal(24, body[countOffset + 1]);
        Assert.Equal(projectedItem.Value, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(countOffset + 2)));
        Assert.Equal(physicalItem.HasValue ? 321 : 0, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(countOffset + 6)));
    }
}
