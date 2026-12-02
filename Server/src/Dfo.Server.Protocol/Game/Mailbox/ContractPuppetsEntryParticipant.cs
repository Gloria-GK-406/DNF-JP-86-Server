using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.Mailbox;

/// <summary>Mails the selected character the daily contract puppets it is missing.</summary>
internal sealed class ContractPuppetsEntryParticipant(ISelectedSessionDomainService sessions, IQuestHelperPuppetDomainService puppets)
    : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.ContractPuppets;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        var session = context.Session;
        if (!sessions.IsSelected(session))
            throw new InvalidOperationException("Selected session changed before puppet delivery.");
        _ = await puppets.EnsureDailyAsync(session.AccountId, session.CharacterId, cancellationToken).ConfigureAwait(false);
    }
}
