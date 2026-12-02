using Dfo.Server.Testing;

namespace Dfo.Server.Networking.Tests.Characterization;

/// <summary>
/// The session entry on the wire: one player logs in, creates a character and selects it, and every frame the server
/// sends is compared byte for byte with the golden transcript recorded before the entry was recomposed.
/// </summary>
/// <remarks>
/// Unlike <see cref="SelectCharacterSuccessCharacterizationTests"/>, this pins the whole transcript only and keeps no
/// reviewed list of frame identities: the golden itself is the reference for the entry's frames, audiences and order.
/// </remarks>
[Collection(CharacterizationCollection.Name)]
public sealed class SessionEntryWireCharacterizationTests
{
    [PvfFact]
    public async Task Login_create_and_select_send_the_recorded_entry_transcript()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        await using var server = await CharacterizationHost.StartAsync(null, timeout.Token);
        using var player = await server.EnterWorldAsync("player", "solo-player", "Probe", timeout.Token);

        await CharacterizationTranscript.AssertMatchesAsync("j-session-entry", player, timeout.Token);
    }
}
