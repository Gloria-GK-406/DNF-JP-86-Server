using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Application.Guilds;

namespace Dfo.Server.Application.Events;

internal sealed class GuildRedPacketEntranceEvent : IManagedEventDeclaration
{
    public static ManagedEventDefinition Definition { get; } = new(2378, "guild-red-packet-entrance",
        new(0, "initial", false, "公会红包", "公会红包", "在公会窗口购买、查看和领取红包。", "", "", null, null),
        SupportsNewSeason: false)
    {
        Calendar = [new() { HasDetail = false }],
    };

    // A21 looks up the event identity when it opens the guild window.
}
