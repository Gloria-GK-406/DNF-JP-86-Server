using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Protocol.Game.EquipmentSynthesizer;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class EquipmentSynthesizerTests
{
    private const int Synthesizer = 1252;
    private const int First = 10110;
    private const int Second = 10486;
    private static readonly byte[] CapturedConfirmation = Convert.FromHexString("46001200130002");

    [SkippableTheory]
    [InlineData(10110, 10486, 2)]
    [InlineData(27651, 27675, 3)]
    public async Task Native_confirmation_settles_once_and_projects_the_native_result_before_inventory(
        int first, int second, int rarity)
    {
        Skip.If(new PvfContentOptions().ResolveArchivePath() is null, "PVF_ARCHIVE_PATH is unavailable.");
        using var fixture = Create();
        var definitions = fixture.Services.GetRequiredService<IEquipmentSynthesizerDefinitionSource>().Load();
        await Seed(fixture, first, second);

        await Send(fixture, 32, CapturedConfirmation);

        var reply = Assert.IsType<EquipmentSynthesizerResponse>(fixture.Sender.Messages.FirstOrDefault());
        Assert.Equal(0, reply.Error);
        Assert.NotNull(reply.Receipt);
        var batch = Assert.Single(fixture.Sender.Batches);
        var body = batch.Frames[0][15..];
        Assert.Equal(0x0145, BitConverter.ToUInt16(batch.Frames[0], 1));
        Assert.Equal(83, body.Length);
        Assert.Equal(new byte[] { 1, 0, 18, 0, 1, 0, 0, 0, 0, 19, 0, 1, 0, 0, 0,
            0, 70, 0, 1, 0, 0, 0 }, body[..22]);
        Assert.Equal(4, BitConverter.ToInt32(body, 62));
        Assert.Equal(8, BitConverter.ToInt32(body, 70));
        var result = BitConverter.ToInt32(body, 24);
        Assert.DoesNotContain(result, new[] { first, second });
        Assert.Equal(1, fixture.Count(result));
        Assert.Equal(0, fixture.Count(first));
        Assert.Equal(0, fixture.Count(second));
        var resultTemplate = definitions.Items[result];
        var inputLevel = (definitions.Items[first].Level + definitions.Items[second].Level) / 2;
        Assert.Equal(rarity, resultTemplate.Rarity);
        Assert.InRange(resultTemplate.Level, inputLevel, Math.Min(definitions.MaximumLevel, inputLevel + definitions.MaximumBonus));
        Assert.Equal(1, fixture.Count(Synthesizer));
        Assert.Equal(100000, fixture.Gold);
        Assert.NotEmpty(batch.Frames[1..]);
        Assert.All(batch.Frames[1..], frame => Assert.Equal(0x000E, BitConverter.ToUInt16(frame, 1)));

        await Send(fixture, 32, CapturedConfirmation);
        Assert.Single(fixture.Sender.Messages.OfType<EquipmentSynthesizerResponse>());
        await Send(fixture, 33, CapturedConfirmation);
        Assert.Equal(0x11, fixture.Sender.Messages.OfType<EquipmentSynthesizerResponse>().Last().Error);
        Assert.Equal(1, fixture.Count(result));
        Assert.Equal(1, fixture.Count(Synthesizer));
    }

    [SkippableTheory]
    [InlineData("46001200120002", 1252, 1, false, 0x11)]
    [InlineData("46001200130003", 1252, 1, false, 0x11)]
    [InlineData("46001200130002", 1251, 1, false, 0x16)]
    [InlineData("46001200130002", 1252, 0, false, 0x11)]
    [InlineData("46001200130002", 1252, 1, true, 0x11)]
    public async Task Invalid_or_interrupted_synthesis_preserves_assets(string body, int stone, byte seal,
        bool failInsert, byte error)
    {
        Skip.If(new PvfContentOptions().ResolveArchivePath() is null, "PVF_ARCHIVE_PATH is unavailable.");
        using var fixture = Create();
        await Seed(fixture, First, Second, stone, seal);
        if (failInsert)
            fixture.Sql("CREATE TRIGGER reject_synthesizer_grant BEFORE INSERT ON item_slots BEGIN SELECT RAISE(ABORT,'synthesizer-test'); END");

        await Send(fixture, 32, Convert.FromHexString(body));

        var response = Assert.IsType<EquipmentSynthesizerResponse>(Assert.Single(fixture.Sender.Messages));
        Assert.Equal(error, response.Error);
        Assert.Null(response.Receipt);
        Assert.Equal(1, fixture.Count(First));
        Assert.Equal(1, fixture.Count(Second));
        Assert.Equal(2, fixture.Count(stone));
        Assert.Equal(100000, fixture.Gold);
    }

    private static ShopFixture Create() => new(services =>
        services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>(), useArchive: true);

    private static async Task Seed(ShopFixture fixture, int first, int second, int stone = Synthesizer, byte seal = 1)
    {
        await fixture.SeedCore(18, StackableItemCore.Create(1, first, 1) with { SealFlag = 1, Durability = 28 });
        await fixture.SeedCore(19, StackableItemCore.Create(1, second, 1) with { SealFlag = seal, Durability = 33 });
        await fixture.Seed(70, stone, 2, 2);
    }

    private static ValueTask Send(ShopFixture fixture, ushort sequence, byte[] body) =>
        EffectRequestTransport.SendRaw(fixture, new(1, 0x0145, 0, sequence), body);
}
