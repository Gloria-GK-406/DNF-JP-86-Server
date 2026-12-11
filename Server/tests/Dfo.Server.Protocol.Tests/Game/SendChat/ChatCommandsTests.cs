using System.Text;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Tests.Game.SendChat;

public sealed class ChatCommandsTests
{
    [Fact]
    public void A_command_word_registered_twice_fails_when_the_table_is_built()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            new ChatCommands([new FakeCommand("!fish", ChatCommandStage.AfterChecks), new FakeCommand("!FISH", ChatCommandStage.BeforeChecks)]));

        Assert.Contains("!FISH", failure.Message);
    }

    [Theory]
    [InlineData("!fish", true)]
    [InlineData("!fish cast 2", true)]
    [InlineData("  !Fish cast", true)]
    [InlineData("!fishing", false)]
    [InlineData("hello !fish", false)]
    [InlineData("", false)]
    public async Task A_line_reaches_the_command_its_first_word_names(string text, bool reached)
    {
        var fish = new FakeCommand("!fish", ChatCommandStage.AfterChecks);
        var commands = new ChatCommands([fish]);

        var result = await commands.HandleAsync(ChatCommandStage.AfterChecks, Line(text), default);

        Assert.Equal(reached ? true : null, result);
        Assert.Equal(reached ? 1 : 0, fish.Lines.Count);
    }

    [Fact]
    public async Task A_command_is_offered_only_at_its_own_stage_and_may_decline_the_line()
    {
        var early = new FakeCommand("!early", ChatCommandStage.BeforeChecks);
        var declining = new FakeCommand("!maybe", ChatCommandStage.AfterChecks) { Result = null };
        var commands = new ChatCommands([early, declining]);

        Assert.Null(await commands.HandleAsync(ChatCommandStage.AfterChecks, Line("!early"), default));
        Assert.Empty(early.Lines);
        Assert.Equal(true, await commands.HandleAsync(ChatCommandStage.BeforeChecks, Line("!early"), default));
        Assert.Null(await commands.HandleAsync(ChatCommandStage.AfterChecks, Line("!maybe now"), default));
        Assert.Single(declining.Lines);
    }

    private static ChatCommandLine Line(string text) => new(
        new CommandExecutionContext(Guid.NewGuid(), typeof(GameSendChatCommand), typeof(object)),
        new NetworkDispatchContext(new NetworkConnectionContext(new("chat"), NetworkEndpointKind.Game, 10011)),
        new SendChatRequest(GameMessageMetadata.Empty, 0, 0, 0, Encoding.ASCII.GetBytes(text), null, null), null);

    private sealed class FakeCommand(string word, ChatCommandStage stage) : IChatCommandParticipant
    {
        public bool? Result { get; init; } = true;
        public List<ChatCommandLine> Lines { get; } = [];
        public string Command => word;
        public ChatCommandStage Stage => stage;

        public ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct)
        {
            Lines.Add(line);
            return ValueTask.FromResult(Result);
        }
    }
}
