namespace Dfo.Server.Abstractions.Content;

public interface IAuraPartyTeleportContentSource
{
    TimeSpan? CooldownOf(int itemId);
}
