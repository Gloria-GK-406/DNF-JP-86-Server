using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.StateSynchronization;

/// <summary>Shows the selected character the lottery counter experiment's state, when the experiment is on.</summary>
/// <remarks>Only when the frames after the completion marker are sent; each time it is shown, it is logged.</remarks>
internal sealed class LotteryCounterEntryParticipant(LotteryCounterExperimentOptions experiment,
    ILogger<LotteryCounterEntryParticipant> logger) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.LotteryExperiment;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (!context.SendsTrailingFrames || experiment is not { Enabled: true }) return;
        await context.Frames.RegisterExplicitAsync(
            new GameExplicitMessageDelivery([new LotteryCounterStateMessage(experiment.Current, experiment.Threshold)], []),
            cancellationToken).ConfigureAwait(false);
        logger.LogInformation("Lottery counter experiment character={CharacterId}: current={Current} threshold={Threshold}",
            context.Session.CharacterId, experiment.Current, experiment.Threshold);
    }
}
