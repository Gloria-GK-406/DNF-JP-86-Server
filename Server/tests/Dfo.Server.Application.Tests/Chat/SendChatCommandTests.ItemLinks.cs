using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Chat;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Protocol.Game.SendChat;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Chat;

public sealed partial class SendChatCommandTests
{
    private const int LinkItemId = 3000;
    private const int LinkAttributeSeed = 987654;
    private const int LinkBagSlot = 9;
    private const string LinkItemName = "試験装備";

    [Theory]
    [InlineData(3)]
    [InlineData(2)]
    public async Task Owned_equipment_reaches_the_area_or_party_with_a_server_snapshot(byte mode)
    {
        using var w = LinkWorld();
        var recipient = w.Add(2, FirstChannel, SpeakerArea);
        var blocked = w.Add(3, FirstChannel, SpeakerArea);
        var outsider = w.Add(4, FirstChannel, OtherArea);
        if (mode == 2) w.FormParty(w.Speaker, recipient, blocked);
        await BlacklistAsync(w, blocked, w.Speaker);
        await w.Fixture.SeedCore(LinkBagSlot, LinkGear().ToCore());

        await w.SendRawAsync(w.Speaker, 0x01A9, LinkBody(mode));

        Assert.Empty(w.MessagesFor(blocked));
        Assert.Empty(w.MessagesFor(outsider));
        foreach (var reached in new[] { w.Speaker, recipient })
        {
            var line = Assert.IsType<ItemLinkChatLine>(Assert.Single(w.MessagesFor(reached)));
            Assert.Equal(mode, line.Line.Mode);
            Assert.Equal("\u007flook \u007f[試験装備]\u007f"u8.ToArray(), line.Line.Text);
            var item = Assert.Single(line.Items);
            Assert.Equal(new ChatItemLinkKey(LinkItemId, LinkAttributeSeed), item.Key);
            Assert.Equal((byte)8, item.Attribute);
            Assert.Equal((ushort)22, item.Durability);
            Assert.Equal(1234, item.EnchantCardId);
            var frame = Assert.Single(w.FramesFor(reached));
            Assert.Equal(new byte[] { 0, 0x73, 1 }, frame[..3]);
            Assert.Equal((byte)1, frame[^141]);
            Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(frame.Length - 140)));
            Assert.Equal((byte)8, frame[^128]);
        }
        Assert.Equal((ushort)22, await w.Fixture.Durability(InventoryContainerType.Main, LinkBagSlot));
    }

    [Fact]
    public async Task Whisper_projects_the_speaker_name_across_channels_only_to_the_target()
    {
        using var w = LinkWorld();
        var target = w.Add(2, DuelChannel, OtherArea);
        var outsider = w.Add(3, FirstChannel, SpeakerArea);
        await w.Fixture.SeedCore(LinkBagSlot, LinkGear().ToCore());

        await w.SendRawAsync(w.Speaker, 0x01A9, LinkBody(1, "chat2"));

        Assert.Empty(w.MessagesFor(w.Speaker));
        Assert.Empty(w.MessagesFor(outsider));
        var line = Assert.IsType<NamedItemLinkChatLine>(Assert.Single(w.MessagesFor(target)));
        Assert.Equal("shop1"u8.ToArray(), line.Line.SenderName);
        Assert.Equal(LinkItemName, Assert.Single(line.Items).Name);
        Assert.Equal(new byte[] { 0, 0x74, 1 }, Assert.Single(w.FramesFor(target))[..3]);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("different seed")]
    [InlineData("ambiguous")]
    [InlineData("expired")]
    [InlineData("moved to equipped")]
    [InlineData("changed character")]
    public async Task Refused_item_links_do_not_broadcast_or_consume_a_megaphone(string reason)
    {
        using var w = LinkWorld();
        var other = w.Add(2, DuelChannel, OtherArea);
        var old = w.Speaker;
        var gear = LinkGear();
        if (reason == "different seed") gear = gear with { InstanceValue = LinkAttributeSeed + 1 };
        if (reason == "expired") gear = gear with { ExpireTime = 1 };
        if (reason != "missing") await w.Fixture.SeedCore(LinkBagSlot, gear.ToCore());
        if (reason == "ambiguous") await w.Fixture.SeedCore(LinkBagSlot + 1, gear.ToCore());
        if (reason == "moved to equipped")
            w.Fixture.Sql("UPDATE item_slots SET list_type=3, slot_index=0 WHERE owner_scope='character' AND owner_id=1 AND list_type=0 AND slot_index=9");
        if (reason == "changed character")
        {
            w.Release(old);
            w.Fixture.Select(2);
        }
        await w.Fixture.Seed(MegaphoneSlot, 36, 1);

        await w.SendRawAsync(old, 0x01A9, LinkBody(11, aux: (uint)MegaphoneSlot));

        w.AssertRefused(0x01A9);
        Assert.Empty(w.MessagesFor(other));
        Assert.Equal(1, w.Fixture.Count(36));
    }

    [Fact]
    public async Task Simultaneous_link_megaphones_use_the_last_horn_only_once()
    {
        using var w = LinkWorld();
        var other = w.Add(2, DuelChannel, OtherArea);
        await w.Fixture.SeedCore(LinkBagSlot, LinkGear().ToCore());
        await w.Fixture.Seed(MegaphoneSlot, 36, 1);
        var body = LinkBody(11, aux: (uint)MegaphoneSlot);

        await Task.WhenAll(w.SendRawAsync(w.Speaker, 0x01A9, body), w.SendRawAsync(w.Speaker, 0x01A9, body));

        Assert.IsType<ItemLinkMegaphone>(Assert.Single(w.MessagesFor(other)));
        Assert.Equal(new byte[] { 0, 0x75, 1 }, Assert.Single(w.FramesFor(other))[..3]);
        var own = w.MessagesFor(w.Speaker);
        Assert.Equal(3, own.Count);
        Assert.IsType<ItemLinkMegaphone>(own[0]);
        Assert.Equal("InventoryDeltaMessage", own[1].GetType().Name);
        Assert.IsType<ItemLinkChatRefusal>(own[2]);
        Assert.Equal(0, w.Fixture.Count(36));
        Assert.Equal(1, w.Fixture.Count(LinkItemId));
    }

    private static ChatWorld LinkWorld() => new(services => services.AddSingleton<IItemCatalogSource, LinkTestContent>());

    private static ItemSnapshot LinkGear() => new()
    {
        ItemId = LinkItemId,
        LegacyKind = 1,
        Type = ItemTraits.Equipment,
        InstanceValue = LinkAttributeSeed,
        Attribute = 8,
        Durability = 22,
        EnchantCardId = 1234,
    };

    private static byte[] LinkBody(byte mode, string? target = null, uint aux = 0)
    {
        var prefix = Chat(mode, "\u007flook \u007f[client label]\u007f", target, aux);
        var body = new byte[prefix.Length + 141];
        prefix.CopyTo(body, 0);
        body[prefix.Length] = 1;
        var record = body.AsSpan(prefix.Length + 1);
        record.Fill(0xFF);
        BinaryPrimitives.WriteInt32LittleEndian(record[4..], LinkItemId);
        BinaryPrimitives.WriteInt32LittleEndian(record[8..], LinkAttributeSeed);
        return body;
    }

    private sealed class LinkTestContent : IItemCatalogSource
    {
        public ValueTask<IReadOnlyList<ItemCatalogEntry>> SearchAsync(ItemCatalogFilter filter, CancellationToken ct) =>
            throw new NotSupportedException();

        public ValueTask<ItemCatalogEntry?> FindAsync(int itemId, CancellationToken ct) => ValueTask.FromResult<ItemCatalogEntry?>(
            itemId == LinkItemId ? new(itemId, LinkItemName, "equipment", "weapon", 1, 1) : null);
    }
}
