using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.SelectCharacter.Entry;

/// <summary>One selection entry as it stands, carried from stage to stage.</summary>
/// <remarks>
/// Belongs to the fixed steps and the coordinator: they record what a fixed step established, the coordinator
/// records what a participant changed and committed. A participant never sees this type; it reads the entry through
/// <see cref="ISessionEntryContext"/>, which also decides what of it the participant's stage may read. A fact a
/// stage needs and that is not recorded yet fails that stage instead of reading a default.
/// </remarks>
internal sealed class SessionEntryState(NetworkConnectionContext connection, AccountId account, ushort rosterIndex,
    ChannelEntryIdentity channel, bool sendsTrailingFrames)
{
    private SelectedSessionIdentity? session;
    private ActiveCharacterState? character;
    private SelectCharacterResult? snapshot;
    private PublishedSelectedCharacterSession? publication;

    public NetworkConnectionContext Connection { get; } = connection ?? throw new ArgumentNullException(nameof(connection));

    public AccountId Account { get; } = account;

    public ushort RosterIndex { get; } = rosterIndex;

    public ChannelEntryIdentity Channel { get; } = channel ?? throw new ArgumentNullException(nameof(channel));

    public bool SendsTrailingFrames { get; } = sendsTrailingFrames;

    /// <summary>False once an admission participant left the roster out of this selection.</summary>
    public bool RefreshesRoster { get; private set; } = true;

    public bool IsSelected => session is not null;

    public bool HasSnapshot => snapshot is not null;

    public bool IsPublished => publication is not null;

    public SelectedSessionIdentity Session =>
        session ?? throw new InvalidOperationException("The entry has no selected session yet.");

    public ActiveCharacterState Character =>
        character ?? throw new InvalidOperationException("The entry has no selected character yet.");

    public SelectCharacterResult Snapshot =>
        snapshot ?? throw new InvalidOperationException("The entry snapshot has not been read yet.");

    public PublishedSelectedCharacterSession Publication =>
        publication ?? throw new InvalidOperationException("The entry has not been published yet.");

    /// <summary>Records the selected session and the character preflight found for it.</summary>
    public void Select(SelectedSessionIdentity selected, ActiveCharacterState selectedCharacter)
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(selectedCharacter);
        if (session is not null) throw new InvalidOperationException("The entry has already selected its session.");
        session = selected;
        character = selectedCharacter;
    }

    /// <summary>Records the entry snapshot, read once the character can no longer change.</summary>
    public void Prepare(SelectCharacterResult prepared)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        if (session is null) throw new InvalidOperationException("The entry snapshot needs a selected session.");
        if (snapshot is not null) throw new InvalidOperationException("The entry snapshot has already been read.");
        snapshot = prepared;
    }

    /// <summary>Records what publication planned; the entry is in the world from here on.</summary>
    public void Publish(PublishedSelectedCharacterSession published)
    {
        ArgumentNullException.ThrowIfNull(published);
        if (snapshot is null) throw new InvalidOperationException("Publication needs the entry snapshot.");
        if (publication is not null) throw new InvalidOperationException("The entry has already been published.");
        publication = published;
    }

    internal void SkipRosterRefresh() => RefreshesRoster = false;

    internal void ReplaceCharacter(ActiveCharacterState replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        if (snapshot is not null) throw new InvalidOperationException("The character can no longer change once the snapshot is read.");
        _ = Character;
        character = replacement;
    }

    internal void ReplaceSnapshot(SelectCharacterResult replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        _ = Snapshot;
        snapshot = replacement;
    }
}
