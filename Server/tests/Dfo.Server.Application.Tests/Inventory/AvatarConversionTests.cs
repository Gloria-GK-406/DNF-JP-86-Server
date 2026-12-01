using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Protocol.Game.AvatarConversion;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class AvatarConversionTests
{
    [Fact]
    public async Task Weighted_conversion_reproduces_the_selection_for_each_supplied_seed()
    {
        var rules = new AvatarConversionRuleService(new WeightedHatContent());
        var materials = Enumerable.Range(0, 6)
            .Select(slot => new AvatarConversionMaterial(new(BusinessInventorySpace.Avatar, slot), 10));
        var input = new AvatarConversionInput(0, [.. materials], 4);
        var selected = new HashSet<int>();

        for (var seed = 0; seed < 32; seed++)
        {
            var expected = new Random(seed).NextInt64(4) == 0 ? 30 : 31;
            var first = await rules.PlanAsync(0, input, seed, default);
            Assert.Equal(new AvatarConversionRuleService.Plan(AvatarConversionRejection.None, expected), first);
            Assert.Equal(first, await rules.PlanAsync(0, input, seed, default));
            selected.Add(first.OutputTemplateId);
        }

        Assert.Equal(2, selected.Count);
    }

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Captured_requests_settle_once_and_roll_back_a_failed_grant(bool single)
    {
        using var fixture = AvatarCompoundTests.Fixture(configure: services => services.AddAvatarConversionEndpoint());
        var content = fixture.Services.GetRequiredService<IAvatarConversionDefinitionSource>();
        var part = Assert.IsType<AvatarConversionPart>(content.FindPart(QuestJobRequirement.Swordman, "hat avatar"));
        Assert.Equal(101550714, part.CloneTemplateId);
        Assert.Equal(new[] { new AvatarCompoundWeightedItem(101551288, 1000), new AvatarCompoundWeightedItem(101551289, 1000) }, part.Rare);
        var request = Convert.FromHexString(single
            ? "01000700D7890D060400"
            : "00000000B0890D060100B0890D060300D3890D060200B0890D060400D3890D060500D3890D060400");
        var input = Assert.IsType<AvatarConversionInput>(AvatarConversionRequestBody.Decode(request));
        foreach (var material in input.Materials)
        {
            await fixture.SeedCore(material.Slot.Index, StackableItemCore.Create(8, material.TemplateId, 12345 + material.Slot.Index),
                InventoryContainerType.Avatar);
        }
        fixture.Sql("UPDATE items SET avatar_color1=9, avatar_color2=3, avatar_jewel_socket=X'010000000000000000000000000000000000000000000000000000000000' WHERE avatar_jewel_socket IS NOT NULL");
        var destination = input.Materials[0].Slot.Index;
        var gold = fixture.Scalar("SELECT carried_gold FROM character_stats WHERE character_id=1");
        var initial = fixture.Scalar("SELECT COUNT(*) FROM item_slots WHERE list_type=1");
        var original = fixture.Scalar($"SELECT core_uid FROM item_slots WHERE list_type=1 AND slot_index={destination}");
        var invalid = request.ToArray();
        invalid[^2] = 25;

        await Send(invalid, 60);
        Assert.Equal(new byte[] { 0, 0 }, Assert.Single(fixture.Sender.Outbound.Frames)[15..]);
        AssertIntact();

        fixture.Sql("CREATE TRIGGER abort_conversion BEFORE INSERT ON items WHEN NEW.avatar_jewel_socket IS NOT NULL "
            + "BEGIN SELECT RAISE(ABORT, 'forced conversion grant failure'); END;");
        await Send(request, 61);
        Assert.Equal(new byte[] { 0, 0 }, fixture.Sender.Outbound.Frames[^1][15..]);
        AssertIntact();
        fixture.Sql("DROP TRIGGER abort_conversion;");

        await Send(request, 62);
        var frames = fixture.Sender.Outbound.Frames;
        Assert.Equal(4, frames.Count);
        var ack = frames[2];
        Assert.Equal((ushort)0x0320, BinaryPrimitives.ReadUInt16LittleEndian(ack.AsSpan(1)));
        Assert.Equal((ushort)0x000E, BinaryPrimitives.ReadUInt16LittleEndian(frames[3].AsSpan(1)));
        var body = ack[15..];
        Assert.Equal(44 + 4 * input.Materials.Length, body.Length);
        Assert.Equal(new byte[] { 1, (byte)input.Materials.Length }, body[..2]);
        for (var i = 0; i < input.Materials.Length; i++)
        {
            var deduction = body.AsSpan(2 + 4 * i, 4);
            Assert.Equal(1, deduction[0]);
            Assert.Equal(input.Materials[i].Slot.Index, BinaryPrimitives.ReadUInt16LittleEndian(deduction[1..]));
            Assert.Equal(1, deduction[3]);
        }
        var output = body.AsSpan(2 + 4 * input.Materials.Length);
        Assert.Equal(destination, BinaryPrimitives.ReadUInt16LittleEndian(output));
        var template = BinaryPrimitives.ReadInt32LittleEndian(output[2..]);
        Assert.Contains(template, single ? [101550714] : new[] { 101551288, 101551289 });
        Assert.Equal(4, BinaryPrimitives.ReadUInt16LittleEndian(output[10..]));
        Assert.Equal(18, BinaryPrimitives.ReadInt32LittleEndian(output[12..]));
        Assert.Equal(new byte[18], output[16..34].ToArray());
        Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(output[34..]));
        Assert.Equal(new byte[4], output[38..].ToArray());

        Assert.Equal(0, fixture.Scalar($"SELECT COUNT(*) FROM items WHERE item_uid={original}"));
        Assert.Equal(1, fixture.Count(template));
        Assert.Equal(1, fixture.Scalar("SELECT COUNT(*) FROM items WHERE avatar_jewel_socket=zeroblob(30) AND avatar_color1=0 AND avatar_color2=0"));
        Assert.Equal(1, fixture.Scalar("SELECT COUNT(*) FROM item_slots WHERE list_type=1"));
        Assert.Equal(gold, fixture.Scalar("SELECT carried_gold FROM character_stats WHERE character_id=1"));

        await Send(request, 62); // transport retransmission must replay current state without settling again
        await Send(request, 63); // a new request naming the old material also cannot settle
        Assert.Equal(new byte[] { 0, 0 }, fixture.Sender.Outbound.Frames[^1][15..]);
        Assert.Equal(1, fixture.Count(template));
        Assert.Equal(1, fixture.Scalar("SELECT COUNT(*) FROM item_slots WHERE list_type=1"));

        ValueTask Send(byte[] bytes, ushort sequence) => EffectRequestTransport.SendRaw(fixture, new(1, 0x0320, 0, sequence), bytes);
        void AssertIntact()
        {
            Assert.Equal(initial, fixture.Scalar("SELECT COUNT(*) FROM item_slots WHERE list_type=1"));
            Assert.Equal(original, fixture.Scalar($"SELECT core_uid FROM item_slots WHERE list_type=1 AND slot_index={destination}"));
            Assert.Equal(initial, fixture.Scalar("SELECT COUNT(*) FROM items WHERE avatar_color1=9 AND avatar_color2=3"));
            Assert.Equal(gold, fixture.Scalar("SELECT carried_gold FROM character_stats WHERE character_id=1"));
        }
    }

    private sealed class WeightedHatContent : IAvatarConversionDefinitionSource
    {
        private const string Hat = "hat avatar";

        public AvatarConversionPart? FindPart(QuestJobRequirement job, string equipmentType) =>
            job == QuestJobRequirement.Swordman && equipmentType == Hat ? new(Hat, 3, 20, [new(30, 1), new(31, 3)]) : null;

        public ValueTask<AvatarConversionItem?> FindItemAsync(int templateId, CancellationToken ct) =>
            ValueTask.FromResult<AvatarConversionItem?>(templateId switch
            {
                10 => new(new(10, Hat, 2, [4], true, false), IsClone: false, Untradeable: true, Free: false, ConversionEnabled: true),
                20 => new(new(20, Hat, 3, [4], true, false), IsClone: true, Untradeable: true, Free: false, ConversionEnabled: true),
                30 or 31 => new(new(templateId, Hat, 3, [4], true, false), IsClone: false, Untradeable: false, Free: true, ConversionEnabled: true),
                _ => null,
            });
    }
}
