using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Parties;

/// <summary>An owner whose own answers follow which party a character is in, told when that changes.</summary>
/// <remarks>
/// The party service only tells; whatever the owner derives from the change it writes itself. The party service does
/// not know who observes it, so it depends on no observer.
/// </remarks>
internal interface IPartyMembershipObserver
{
    /// <summary>
    /// <paramref name="characters"/> each changed party (joined one, left one, or moved between two), and the change
    /// has taken effect.
    /// </summary>
    /// <remarks>
    /// Called on the thread that made the change, after the party lock is released and before the changing call
    /// returns: an observer reads the party service back under its own lock, which may not wait on the party lock
    /// from inside it.
    /// </remarks>
    void Moved(IReadOnlyList<CharacterId> characters);
}

/// <summary>Where an observer of party membership is attached.</summary>
internal interface IPartyMembershipSource
{
    /// <summary>Tells <paramref name="observer"/> of every later membership change.</summary>
    void Observe(IPartyMembershipObserver observer);
}
