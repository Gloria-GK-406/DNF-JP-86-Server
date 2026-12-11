using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Commands;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.FatigueReward;

internal sealed class FatigueRewardChat(IFatigueRewardDomainService rewards, ICommandWorkUnits units, IGameCommandOutbox outbox,
    TimeProvider clock) : IChatCommandParticipant
{
    public string Command => "!fatigue";
    public ChatCommandStage Stage => ChatCommandStage.AfterChecks;

    public async ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct) =>
        await FatigueRewardPlayerAction.TryHandleChatAsync(line.Execution, line.Recipient, line.Request.Text, rewards, units,
            outbox, clock, ct).ConfigureAwait(false) ? true : null;
}
