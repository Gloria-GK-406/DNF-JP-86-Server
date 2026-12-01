namespace Dfo.Server.Abstractions.World;

public sealed record GiantDragonCard(int Id, int Weight);

/// <summary>A consumed card and the rule decision frozen when the character entered.</summary>
public readonly record struct GiantDragonEntryCard(int Id, bool IsActive)
{
    public int? ActiveId => IsActive ? Id : null;
}
