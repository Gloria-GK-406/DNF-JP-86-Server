using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

/// <summary>
/// An upgrade ticket whose PVF shape only its owning content describes, such as an activity's own tool. The shared
/// reinforcement source asks the reader registered for the item instead of reading it as a random ticket.
/// </summary>
internal interface IPvfUpgradeTicketReader
{
    int ItemId { get; }

    /// <summary>Reads the ticket from its stackable script, or null when the script does not describe one.</summary>
    EquipmentUpgradeTicketDefinition? Read(PvfArchive archive, string path, IReadOnlyList<PvfSection> sections);
}
