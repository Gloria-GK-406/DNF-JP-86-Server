using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.CareerChange;
using Dfo.Server.Protocol.Game.GuildMemberInfo;
using Dfo.Server.Protocol.Game.NpcFavor;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Tests.Game.SelectCharacter;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Tests.Game;

[Trait("Category", "Unit")]
public sealed class CareerChangeCodecTests
{
    [Theory]
    [InlineData(0x01F7, 3)]
    [InlineData(0x0310, 15)]
    public void Native_confirmation_routes_on_its_exact_body_length(int opcode, int length)
    {
        var services = new ServiceCollection();
        new ProtocolModule().ConfigureServices(services, new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        var registration = Assert.Single(provider.GetServices<GameMessageDecoderRegistration>(),
            value => value.Selector == 1 && value.Type == opcode);
        var decoder = (IGameMessageDecoder)provider.GetRequiredService(registration.DecoderType);
        var body = new byte[length];
        body[^1] = 2;
        Assert.NotNull(decoder.Decode(GameMessageMetadata.Empty, body));
        Assert.Throws<InvalidDataException>(() => decoder.Decode(GameMessageMetadata.Empty, new byte[length - 1]));
        Assert.Throws<InvalidDataException>(() => decoder.Decode(GameMessageMetadata.Empty, new byte[length + 1]));
    }

    [Fact]
    public void Paid_confirmation_uses_the_last_byte_of_the_native_callback_buffer()
    {
        var request = Assert.IsType<PaidCareerChangeRequest>(new PaidCareerChangeDecoder().Decode(
            GameMessageMetadata.Empty, [1, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0, 9, 8, 7, 3]));
        Assert.Equal((byte)3, request.GrowType);
        var book = Assert.IsType<CareerChangeBookRequest>(new CareerChangeBookDecoder().Decode(
            GameMessageMetadata.Empty, [0x20, 0x01, 0x04]));
        Assert.Equal(((ushort)288, (byte)4), (book.Slot, book.GrowType));
    }

    [Fact]
    public void Refusals_and_reentry_use_the_native_reader_shapes()
    {
        const int headerLength = 15;
        var encoder = new CareerChangeReplyEncoder();
        Assert.Equal(new byte[] { 0, 0x16 }, Assert.Single(encoder.Encode(
            new CareerChangeReply(true, new(CareerChangeStatus.AdvancementQuestCarried))))[headerLength..]);
        Assert.Equal(new byte[] { 1, 0x16, 0, 0, 0, 3 }, Assert.Single(encoder.Encode(
            new CareerChangeReply(false, new(CareerChangeStatus.InsufficientGold, 3))))[headerLength..]);
        Assert.Equal(new byte[] { 127, 50, 0, 0, 0 }, Assert.Single(new CharacterManageInfoEncoder().Encode(
            new CharacterManageInfoMessage(new(128, 50))))[headerLength..]);
    }

    [Fact]
    public void Entry_projects_the_persisted_history_after_the_current_actor()
    {
        var result = SelectCharacterPayloadTestData.CreateComplete();
        var history = new Dfo.Server.Data.Characters.CharacterCareerChangeState(3, 50);
        result = result with
        {
            Character = result.Character with { CareerChange = history },
            NpcFavor = [new(2, 200, 3)],
        };

        var frames = Dfo.Server.Protocol.Tests.Game.SelectCharacter.EntryBatchComposition.Validated(result, FriendListRefresh.None);
        var projection = Assert.Single(frames.OfType<CharacterManageInfoMessage>());
        Assert.Equal(history, projection.State);
        Assert.Collection(frames.Take(4),
            frame => Assert.IsType<CharacterEntryAcceptedMessage>(frame),
            frame => Assert.IsType<CurrentUserStateMessage>(frame),
            frame => Assert.IsType<GuildMemberInfoMessage>(frame),
            frame => Assert.Same(projection, frame));
        var ready = Assert.Single(frames.OfType<TownReadyStateMessage>());
        var favor = Assert.Single(frames.OfType<NpcFavorPointInfo>());
        Assert.Same(favor, frames.SkipWhile(frame => !ReferenceEquals(frame, ready)).Skip(1).First());
    }
}
