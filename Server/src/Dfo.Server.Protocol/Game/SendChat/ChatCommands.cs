using System.Collections.Frozen;
using System.Text;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.SendChat;

/// <summary>Where in the chat entry a command takes its line. Every command reads only area-chat lines without item links.</summary>
internal enum ChatCommandStage
{
    /// <summary>Before the speaker's session, the text length and the pre-send checks; the command checks what it needs itself.</summary>
    BeforeChecks,
    /// <summary>After those checks, with the speaker known to be in the world.</summary>
    AfterChecks,
}

/// <summary>One chat line offered to a command. <see cref="Speaker"/> is null at <see cref="ChatCommandStage.BeforeChecks"/>.</summary>
internal sealed record ChatCommandLine(CommandExecutionContext Execution, NetworkDispatchContext Dispatch,
    SendChatRequest Request, SelectedSessionIdentity? Speaker)
{
    public SelectedSessionRecipient Recipient => new(
        Speaker ?? throw new InvalidOperationException("The speaker is known only after the chat checks."),
        Dispatch.Connection, Request.Metadata);
}

/// <summary>
/// A text command typed into area chat, owned by one feature. The command word is the line's first space-separated
/// word, compared without case; each word belongs to one command.
/// </summary>
internal interface IChatCommandParticipant
{
    string Command { get; }
    ChatCommandStage Stage { get; }

    /// <summary>The chat command's result, or null when the line is none of this command's forms and posts as chat.</summary>
    ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct);
}

/// <summary>Offers each area-chat line to the command its first word names. A word registered twice fails when the table is built.</summary>
internal sealed class ChatCommands
{
    private readonly FrozenDictionary<string, IChatCommandParticipant> byWord;

    public ChatCommands(IEnumerable<IChatCommandParticipant> participants)
    {
        var index = new Dictionary<string, IChatCommandParticipant>(StringComparer.OrdinalIgnoreCase);
        foreach (var participant in participants)
            if (!index.TryAdd(participant.Command, participant))
                throw new InvalidOperationException(
                    $"Chat command '{participant.Command}' is registered by both {index[participant.Command].GetType().Name} and {participant.GetType().Name}.");
        byWord = index.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    public ValueTask<bool?> HandleAsync(ChatCommandStage stage, ChatCommandLine line, CancellationToken ct) =>
        CommandWord(line.Request.Text) is { } word && byWord.TryGetValue(word, out var participant) && participant.Stage == stage
            ? participant.HandleAsync(line, ct)
            : ValueTask.FromResult<bool?>(null);

    // Matches how the commands read their own lines: the trimmed text up to its first space.
    private static string? CommandWord(byte[] text)
    {
        var line = Encoding.ASCII.GetString(text).Trim();
        var end = line.IndexOf(' ');
        var word = end < 0 ? line : line[..end];
        return word.Length == 0 ? null : word;
    }
}

internal static class ChatCommandRegistration
{
    internal static IServiceCollection AddChatCommand<TParticipant>(this IServiceCollection services)
        where TParticipant : class, IChatCommandParticipant =>
        services.AddScoped<IChatCommandParticipant, TParticipant>();
}
