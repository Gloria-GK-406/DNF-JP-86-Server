using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Chat;

namespace Dfo.Server.Abstractions.Chat;

public interface IChatItemLinkDomainService
{
    ValueTask<IReadOnlyList<ChatItemDisplay>> ReadAsync(CharacterId speaker,
        IReadOnlyList<ChatItemLinkKey> links, CancellationToken ct);
}
