using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Content;

namespace Dfo.Server.Application.Characters;

/// <summary>The cera shop's skill build expansion ticket, which unlocks a character's second skill build.</summary>
/// <remarks>
/// PVF has no tag meaning "unlock a skill build": 70 df_game_r routes item 821 through a hard-coded
/// special-item table to its skill tree handler (Document/tasks/package-opening-328/refs/70-server.md),
/// so the product is recognized by identity, as the rename card is.
/// </remarks>
internal static class SkillBuildExpansionRule
{
    internal const int Ticket = 821;
    internal static readonly SkillBuildId Unlocks = new(1);

    internal static bool Sells(CeraShopProductDefinition product) => product is
    {
        ItemId: Ticket, Category: "[premium]", IsService: true, Count: 1, NotStackableBuy: true, Price.Period: 0,
    };
}
