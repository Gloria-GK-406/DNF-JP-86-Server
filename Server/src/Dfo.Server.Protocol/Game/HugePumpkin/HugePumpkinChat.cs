using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Commands;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.HugePumpkin;

internal sealed class HugePumpkinChat(IHugePumpkinDomainService pumpkin, ICommandWorkUnits units, IGameCommandOutbox outbox,
    TimeProvider clock) : IChatCommandParticipant
{
    public string Command => "!pumpkin";
    public ChatCommandStage Stage => ChatCommandStage.AfterChecks;

    public async ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct) =>
        HugePumpkinCommandFlow.ChatAction(line.Request.Text) is { } action
            ? await HugePumpkinCommandFlow.RunAsync(line.Execution, line.Recipient, action, native: false, pumpkin, units, outbox,
                clock.GetUtcNow(), ct).ConfigureAwait(false)
            : null;
}
