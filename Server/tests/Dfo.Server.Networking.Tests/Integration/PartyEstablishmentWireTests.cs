using System.Buffers.Binary;
using System.Collections.Concurrent;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;
using Dfo.Server.Data.OnlineUsers;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Protocol.Game.Party;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Networking.Tests.Characterization;
using Dfo.Server.Testing;
using static Dfo.Server.Networking.Tests.Characterization.CharacterizationSteps;

namespace Dfo.Server.Networking.Tests.Integration;

[Collection(CharacterizationCollection.Name)]
public sealed class PartyEstablishmentWireTests
{
    [PvfFact]
    public async Task Street_flag_continues_to_the_next_observer_when_one_roster_read_fails()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var reads = new ObserverViewReads();
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?>
            {
                ["StreetAssault:InvitationProbeEnabled"] = "true",
                ["StreetAssault:BattleProbeEnabled"] = "true",
                ["StreetAssault:TownFlagProbeEnabled"] = "true",
                ["StreetAssault:TownObserverHealthProbeEnabled"] = "true",
            },
            Decorate = services => services.Decorate<ISelectedCharacterCurrentViewDomainService>(
                (_, inner) => new FailFirstObserverView(inner, reads)),
        }, ct);
        var (a, b) = await TwoPlayersInTownAsync(server, ct);
        using var first = a;
        using var second = b;
        using var c = await server.EnterWorldAsync("street-failed-watch", "streetfailedwatch", "StreetFail", ct);
        using var d = await server.EnterWorldAsync("street-next-watch", "streetnextwatch", "StreetNext", ct);
        await c.MoveToSharedAreaAsync(ct);
        await d.MoveToSharedAreaAsync(ct);
        await FenceAllAsync(ct, a, b, c, d);
        await a.SendAsync(0x000A, [.. U16(b.WireUserId), 4, 0, 0, 0, 0], ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x01BC), ct);
        await b.SendAsync(0x000B, [.. U16(a.WireUserId), 4, 1, 0, 0, 0], ct);
        await a.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        var earlier = Math.Min(c.WireUserId, d.WireUserId);
        var later = Math.Max(c.WireUserId, d.WireUserId);
        reads.Arm(earlier, later);
        await a.SendAsync(0x0091, [], ct);
        await b.SendAsync(0x0091, [], ct);

        var cFlag = await c.ReadUntilAsync(f => f.Is(0, 0x0086), ct);
        var dFlag = await d.ReadUntilAsync(f => f.Is(0, 0x0086), ct);
        Assert.Equal<byte>(cFlag.Body, dFlag.Body);
        // The second observer is composed immediately. The first only succeeds on the next refresh.
        Assert.Equal<ushort>([earlier, later], reads.Sessions.Take(2));
        await FenceAllAsync(ct, c, d);
        Assert.Single(c.Frames, f => f.Is(0, 0x0086));
        Assert.Single(d.Frames, f => f.Is(0, 0x0086));
    }

    private sealed class ObserverViewReads
    {
        private ushort[]? observers;
        private int failed;
        public ConcurrentQueue<ushort> Sessions { get; } = new();

        public void Arm(ushort first, ushort second) => Volatile.Write(ref observers, [first, second]);

        public void Record(ushort userId)
        {
            if (Volatile.Read(ref observers) is not { } ids || !ids.Contains(userId)) return;
            Sessions.Enqueue(userId);
            if (userId == ids[0] && Interlocked.Exchange(ref failed, 1) == 0)
                throw new InvalidOperationException("Injected failure loading the first spectator's roster.");
        }
    }

    private sealed class FailFirstObserverView(ISelectedCharacterCurrentViewDomainService inner, ObserverViewReads reads)
        : ISelectedCharacterCurrentViewDomainService
    {
        public ValueTask<SelectCharacterResult?> TryLoadAsync(SelectedSessionIdentity session, CancellationToken ct)
        {
            reads.Record(session.WireUserId);
            return inner.TryLoadAsync(session, ct);
        }
    }

    [PvfFact]
    public async Task Street_town_observer_sees_fighters_and_the_latest_valid_health()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?>
            {
                ["StreetAssault:InvitationProbeEnabled"] = "true",
                ["StreetAssault:BattleProbeEnabled"] = "true",
                ["StreetAssault:TownFlagProbeEnabled"] = "true",
                ["StreetAssault:TownObserverHealthProbeEnabled"] = "true",
            },
        }, ct);
        var (a, b) = await TwoPlayersInTownAsync(server, ct);
        using var first = a;
        using var second = b;
        using var c = await server.EnterWorldAsync("street-health-watch", "streethealthwatch", "StreetWatch", ct);
        using var d = await server.EnterWorldAsync("street-health-late", "streethealthlate", "StreetLate", ct);
        await c.MoveToSharedAreaAsync(ct);
        await a.SendAsync(0x000A, [.. U16(b.WireUserId), 4, 0, 0, 0, 0], ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x01BC), ct);
        await b.SendAsync(0x000B, [.. U16(a.WireUserId), 4, 1, 0, 0, 0], ct);
        await a.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        await a.SendAsync(0x0091, [], ct);
        await b.SendAsync(0x0091, [], ct);
        await a.ReadUntilAsync(f => f.Is(0, 0x0082), ct);
        var flag = await c.ReadUntilAsync(f => f.Is(0, 0x0086), ct);
        await c.FenceAsync(ct);
        var roster = c.Frames.Last(f => f.Is(0, 0x0018));
        Assert.Equal<ushort>([c.WireUserId, a.WireUserId, b.WireUserId], AreaRosterUserIds(roster));
        Assert.Equal(1724, BinaryPrimitives.ReadInt16LittleEndian(roster.Body[14..]));
        Assert.Equal(265, BinaryPrimitives.ReadInt16LittleEndian(roster.Body[16..]));
        Assert.Equal(6, roster.Body[18]);
        Assert.Equal(1984, BinaryPrimitives.ReadInt16LittleEndian(roster.Body[22..]));
        Assert.Equal(265, BinaryPrimitives.ReadInt16LittleEndian(roster.Body[24..]));
        Assert.Equal(4, roster.Body[26]);
        Assert.Equal<byte>([2, 0, .. U16(a.WireUserId), 6, .. U16(b.WireUserId), 4], flag.Body[11..]);
        var start = Assert.Single(c.Frames, f => f.Is(0, 0x0003) && f.Body.Length == 7 && f.Body[3] == 5);
        Assert.Equal<byte>([2, .. U16(a.WireUserId), 5, .. U16(b.WireUserId), 5], start.Body);

        await b.SendAsync(0x0095, [43, 0, 0, 0], ct);
        await b.SendAsync(0x0095, [43, 0, 0, 0], ct);
        await b.SendAsync(0x0095, [0x81, 0x26, 0, 0], ct);
        await c.SendAsync(0x0095, [77, 0, 0, 0], ct);
        await c.SendAsync(0x000A, [.. U16(b.WireUserId), 4, 0, 0, 0, 0], ct);
        await FenceAllAsync(ct, b, c, d);
        var health = c.Frames.Where(f => f.Is(0, 0x0088)).ToArray();
        Assert.Equal(3, health.Length);
        Assert.Equal<byte>([.. U16(b.WireUserId), 43, 0, 0, 0], health[^1].Body);
        Assert.DoesNotContain(d.Frames, f => f.Is(0, 0x0088));
        Assert.Equal(1, b.Frames.Count(f => f.Is(0, 0x01BC)));

        await d.MoveToSharedAreaAsync(ct);
        if (!d.Frames.Any(f => f.Is(0, 0x0086))) await d.ReadUntilAsync(f => f.Is(0, 0x0086), ct);
        await FenceAllAsync(ct, c, d);
        Assert.Equal<byte>([.. U16(b.WireUserId), 43, 0, 0, 0], d.Frames.Last(f => f.Is(0, 0x0088)).Body);
        Assert.Equal(4, AreaRosterUserIds(c.Frames.Last(f => f.Is(0, 0x0018))).Length);

        b.Dispose();
        await a.ReadUntilAsync(f => f.Is(0, 0x0089), ct);
        await FenceAllAsync(ct, c, d);
        Assert.Equal(new[] { a.WireUserId, c.WireUserId, d.WireUserId }.Order(),
            AreaRosterUserIds(c.Frames.Last(f => f.Is(0, 0x0018))).Order());
        Assert.DoesNotContain(c.Frames.Concat(d.Frames), f => f.Is(0, 0x0080));
    }

    [PvfFact]
    public async Task Street_battle_flag_is_visible_only_to_town_observers_until_the_battle_ends()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?>
            {
                ["StreetAssault:InvitationProbeEnabled"] = "true",
                ["StreetAssault:BattleProbeEnabled"] = "true",
                ["StreetAssault:TownFlagProbeEnabled"] = "true",
            },
        }, ct);
        var (a, b) = await TwoPlayersInTownAsync(server, ct);
        using var first = a;
        using var second = b;
        using var c = await server.EnterWorldAsync("street-flag-watch", "streetflagwatch", "StreetWatch", ct);
        using var d = await server.EnterWorldAsync("street-flag-late", "streetflaglate", "StreetLate", ct);
        await c.MoveToSharedAreaAsync(ct);
        await FenceAllAsync(ct, a, b, c);
        var aBeforeEntry = a.Frames.Count();
        var bBeforeEntry = b.Frames.Count();

        await a.SendAsync(0x000A, [.. U16(b.WireUserId), 4, 0, 0, 0, 0], ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x01BC), ct);
        await b.SendAsync(0x000B, [.. U16(a.WireUserId), 4, 1, 0, 0, 0], ct);
        var room = await a.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        var aEntry = a.Frames.Skip(aBeforeEntry).ToArray();
        var bEntry = b.Frames.Skip(bBeforeEntry).ToArray();
        await a.SendAsync(0x0091, [], ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x0081), ct);
        await c.FenceAsync(ct);
        Assert.DoesNotContain(c.Frames, f => f.Is(0, 0x0086));

        await b.SendAsync(0x0091, [], ct);
        await a.ReadUntilAsync(f => f.Is(0, 0x0082), ct);
        using var flagTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        flagTimeout.CancelAfter(TimeSpan.FromSeconds(4));
        var created = await c.ReadUntilAsync(f => f.Is(0, 0x0086), flagTimeout.Token);
        byte[] flag = [1, 0, .. room.Body[..4], 1, .. U16(1854), .. U16(255), 0, 0];
        Assert.Equal<byte>(flag, created.Body);
        await d.FenceAsync(ct);
        Assert.DoesNotContain(d.Frames, f => f.Is(0, 0x0086));

        await d.MoveToSharedAreaAsync(ct);
        var late = d.Frames.SingleOrDefault(f => f.Is(0, 0x0086))
            ?? await d.ReadUntilAsync(f => f.Is(0, 0x0086), ct);
        Assert.Equal<byte>(flag, late.Body);

        await c.SendAsync(0x0024, Convert.FromHexString("01020B0086010501000000000000"), ct);
        await c.FenceAsync(ct);
        var previousVisit = c.Frames.Count();
        await c.MoveToSharedAreaAsync(ct);
        var revisited = c.Frames.Skip(previousVisit).SingleOrDefault(f => f.Is(0, 0x0086))
            ?? await c.ReadUntilAsync(f => f.Is(0, 0x0086), ct);
        Assert.Equal<byte>(flag, revisited.Body);

        await b.SendAsync(0x0093, new byte[17], ct);
        byte[] removed = [1, 0, .. room.Body[..4], 0];
        var existingRemoval = await c.ReadUntilAsync(f => f.Is(0, 0x0086), ct);
        var lateRemoval = await d.ReadUntilAsync(f => f.Is(0, 0x0086), ct);
        Assert.Equal<byte>(removed, existingRemoval.Body);
        Assert.Equal<byte>(removed, lateRemoval.Body);
        await FenceAllAsync(ct, a, b, c, d);
        Assert.DoesNotContain(a.Frames.Concat(b.Frames), f => f.Is(0, 0x0086));
        Assert.DoesNotContain(c.Frames.Concat(d.Frames), f => f.Is(0, 0x0080));
        Assert.Equal(3, c.Frames.Count(f => f.Is(0, 0x0086)));
        Assert.Equal(2, d.Frames.Count(f => f.Is(0, 0x0086)));
        ushort[] restored = [a.WireUserId, b.WireUserId, c.WireUserId, d.WireUserId];
        foreach (var client in new[] { a, b, c, d })
        {
            var ids = AreaRosterUserIds(client.Frames.Last(f => f.Is(0, 0x0018)));
            Assert.Equal(client.WireUserId, ids[0]);
            Assert.Equal(restored.Order(), ids.Order());
        }

        Assert.Equal<ushort>([a.WireUserId, b.WireUserId],
            AreaRosterUserIds(Assert.Single(aEntry.TakeWhile(f => !f.Is(0, 0x0080)), f => f.Is(0, 0x0018))));
        Assert.Equal<ushort>([b.WireUserId, a.WireUserId],
            AreaRosterUserIds(Assert.Single(bEntry.TakeWhile(f => !f.Is(0, 0x0080)), f => f.Is(0, 0x0018))));
    }

    private static ushort[] AreaRosterUserIds(WireFrame frame)
    {
        var count = BinaryPrimitives.ReadUInt16LittleEndian(frame.Body[2..]);
        Assert.Equal(4 + count * 8, frame.Body.Length);
        return Enumerable.Range(0, count)
            .Select(index => BinaryPrimitives.ReadUInt16LittleEndian(frame.Body[(4 + index * 8)..])).ToArray();
    }

    [PvfFact]
    public async Task Street_battle_waits_for_both_players_and_returns_them_to_town_after_one_defeat()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new StreetBattleClock();
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Clock = clock,
            Settings = new Dictionary<string, string?>
            {
                ["StreetAssault:InvitationProbeEnabled"] = "true",
                ["StreetAssault:BattleProbeEnabled"] = "true",
            },
        }, ct);
        var (a, b) = await TwoPlayersInTownAsync(server, ct);
        using var first = a;
        using var second = b;
        using var c = await server.EnterWorldAsync("street-watch", "streetwatch", "StreetWatch", ct);
        await c.MoveToSharedAreaAsync(ct);
        await FenceAllAsync(ct, c, a, b);
        var observerStart = c.Frames.Count();
        byte[] invite = [.. U16(b.WireUserId), 4, 0, 0, 0, 0];
        byte[] accept = [.. U16(a.WireUserId), 4, 1, 0, 0, 0];

        await a.SendAsync(0x000A, invite, ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x01BC), ct);
        await b.SendAsync(0x000B, accept, ct);
        var aRoom = await a.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        var bRoom = await b.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        Assert.Equal<byte>(aRoom.Body, bRoom.Body);
        Assert.Equal<byte>([1, 1, 4, .. U16(a.WireUserId), .. U16(b.WireUserId), 2,
            0, 1, .. U16(a.WireUserId), 1, 2, .. U16(b.WireUserId), 0], aRoom.Body[4..]);
        Assert.Contains(a.Frames, f => f.Is(0, 0x000B));

        await a.SendAsync(0x0091, [], ct);
        await a.SendAsync(0x0091, [], ct);
        await b.SendAsync(0x0093, new byte[17], ct);
        await c.SendAsync(0x0091, [], ct);
        await FenceAllAsync(ct, a, b, c);
        Assert.Equal<byte>(U16(a.WireUserId), Assert.Single(b.Frames, f => f.Is(0, 0x0081)).Body);
        Assert.DoesNotContain(a.Frames, f => f.Is(0, 0x0082) || f.Is(0, 0x0084));

        await b.SendAsync(0x0091, [], ct);
        Assert.Empty((await a.ReadUntilAsync(f => f.Is(0, 0x0082), ct)).Body.ToArray());
        await b.ReadUntilAsync(f => f.Is(0, 0x0082), ct);
        await b.SendAsync(0x0093, new byte[17], ct);
        await b.SendAsync(0x0093, new byte[17], ct);
        await FenceAllAsync(ct, b, a, c);
        foreach (var client in new[] { a, b })
        {
            Assert.Equal<byte>(U16(b.WireUserId), Assert.Single(client.Frames, f => f.Is(0, 0x0083)).Body);
            Assert.Equal<byte>([0], Assert.Single(client.Frames, f => f.Is(0, 0x0084)).Body);
            Assert.Single(client.Frames, f => f.Is(0, 0x0089));
            Assert.DoesNotContain(client.Frames, f => f.Is(0, 0x01F7));
        }
        Assert.DoesNotContain(c.Frames.Skip(observerStart), f => f.IsNoti && f.Type is >= 0x0080 and <= 0x0089);
        await a.SendAsync(0x00F4, [], ct);
        await b.SendAsync(0x00F4, [], ct);
        var winningNotice = await a.ReadUntilAsync(f => f.Is(0, 0x01F7), ct);
        var losingNotice = await b.ReadUntilAsync(f => f.Is(0, 0x01F7), ct);
        Assert.Equal(0, winningNotice.Body[0]);
        Assert.Equal(0, losingNotice.Body[0]);
        Assert.Contains("获胜", System.Text.Encoding.UTF8.GetString(winningNotice.Body[5..]));
        Assert.Contains("战败", System.Text.Encoding.UTF8.GetString(losingNotice.Body[5..]));
        await a.SendAsync(0x00F4, [], ct);
        await a.FenceAsync(ct);
        Assert.Single(a.Frames, f => f.Is(0, 0x01F7));

        await a.SendAsync(0x000A, invite, ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x01BC), ct);
        await b.SendAsync(0x000B, accept, ct);
        await a.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        await a.SendAsync(0x0091, [], ct);
        await b.SendAsync(0x0091, [], ct);
        await a.ReadUntilAsync(f => f.Is(0, 0x0082), ct);
        clock.Advance(TimeSpan.FromMinutes(3));
        await a.ReadUntilAsync(f => f.Is(0, 0x0089), ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x0089), ct);
        await a.SendAsync(0x00F4, [], ct);
        var timeoutNotice = await a.ReadUntilAsync(f => f.Is(0, 0x01F7), ct);
        Assert.Contains("未分胜负", System.Text.Encoding.UTF8.GetString(timeoutNotice.Body[5..]));
        Assert.Single(a.Frames, f => f.Is(0, 0x0083));

        await a.SendAsync(0x000A, invite, ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x01BC), ct);
        await b.SendAsync(0x000B, accept, ct);
        await a.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        await a.SendAsync(0x00A7, [], ct);
        await a.ReadUntilAsync(f => f.Is(0, 0x0089), ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x0089), ct);

        await a.SendAsync(0x000A, invite, ct);
        await b.ReadUntilAsync(f => f.Is(0, 0x01BC), ct);
        await b.SendAsync(0x000B, accept, ct);
        await a.ReadUntilAsync(f => f.Is(0, 0x0080), ct);
        b.Dispose();
        await a.ReadUntilAsync(f => f.Is(0, 0x0089), ct);
        var fallback = await a.ReadUntilAsync(f => f.Is(0, 0x01F7), ct);
        Assert.Contains("对手断线", System.Text.Encoding.UTF8.GetString(fallback.Body[5..]));
        Assert.Equal(4, a.Frames.Count(f => f.Is(0, 0x0084)));
    }

    private sealed class StreetBattleClock : TimeProvider
    {
        private long offset;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow.AddTicks(Interlocked.Read(ref offset));
        public void Advance(TimeSpan span) => Interlocked.Add(ref offset, span.Ticks);
    }

    [PvfFact]
    public async Task Street_invitation_closes_both_windows_when_the_invitee_changes_area()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?> { ["StreetAssault:InvitationProbeEnabled"] = "true" },
        }, ct);
        var (inviter, invitee) = await TwoPlayersInTownAsync(server, ct);
        using var first = inviter;
        using var second = invitee;
        byte[] invite = [.. U16(invitee.WireUserId), 4, 0, 0, 0, 0];

        await inviter.SendAsync(0x000A, invite, ct);
        await inviter.ReadUntilAsync(f => f.Is(0, 0x01BD), ct);
        await invitee.ReadUntilAsync(f => f.Is(0, 0x01BC), ct);

        await invitee.SendAsync(0x0024, Convert.FromHexString("01020B0086010501000000000000"), ct);
        var inviterClosed = await inviter.ReadUntilAsync(f => f.Is(1, 0x000A), ct);
        Assert.Equal<byte>([0, 0x85, 4, 0, 0, 0, 0], inviterClosed.Body);
        var inviteeClosed = await invitee.ReadUntilAsync(f => f.Is(1, 0x000B), ct);
        Assert.Equal<byte>([0, 0x85, 4], inviteeClosed.Body);

        await invitee.MoveToSharedAreaAsync(ct);
        await inviter.SendAsync(0x000A, invite, ct);
        await inviter.ReadUntilAsync(f => f.Is(0, 0x01BD), ct);
        var reopened = await invitee.ReadUntilAsync(f => f.Is(0, 0x01BC), ct);
        Assert.Equal<byte>([.. U16(inviter.WireUserId), 4], reopened.Body);
    }

    [PvfFact]
    public async Task Street_invitation_can_be_declined_accepted_and_cleared_on_disconnect()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?> { ["StreetAssault:InvitationProbeEnabled"] = "true" },
        }, ct);
        var (inviter, invitee) = await TwoPlayersInTownAsync(server, ct);
        using var first = inviter;
        using var second = invitee;
        using var observer = await server.EnterWorldAsync("street-c", "streetc", "StreetC", ct);
        await observer.MoveToSharedAreaAsync(ct);
        await FenceAllAsync(ct, observer, inviter, invitee);
        var a = inviter.Frames.Count();
        var b = invitee.Frames.Count();
        var c = observer.Frames.Count();

        await inviter.SendAsync(0x000A, [.. U16(invitee.WireUserId), 4, 0, 0, 0, 0], ct);
        await FenceAllAsync(ct, inviter, invitee, observer);
        Assert.Equal<byte>([.. U16(invitee.WireUserId), 4],
            Assert.Single(inviter.Frames.Skip(a), f => f.Is(0, 0x01BD)).Body);
        Assert.Equal<byte>([.. U16(inviter.WireUserId), 4],
            Assert.Single(invitee.Frames.Skip(b), f => f.Is(0, 0x01BC)).Body);
        Assert.DoesNotContain(observer.Frames.Skip(c), f => f.Is(0, 0x01BC) || f.Is(0, 0x01BD));

        await observer.SendAsync(0x000B, [.. U16(inviter.WireUserId), 4, 0, 0, 0, 0], ct);
        await FenceAllAsync(ct, observer, inviter);
        Assert.DoesNotContain(inviter.Frames.Skip(a), f => f.Is(1, 0x000A));

        await invitee.SendAsync(0x000B, [.. U16(inviter.WireUserId), 4, 0, 0, 0, 0], ct);
        await FenceAllAsync(ct, invitee, inviter);
        Assert.Equal(new byte[] { 0, 0x85, 4, 0, 0, 0, 0 },
            Assert.Single(inviter.Frames.Skip(a), f => f.Is(1, 0x000A)).Body);

        await inviter.SendAsync(0x000A, [.. U16(invitee.WireUserId), 4, 0, 0, 0, 0], ct);
        await FenceAllAsync(ct, inviter, invitee);
        Assert.Equal(2, invitee.Frames.Skip(b).Count(f => f.Is(0, 0x01BC)));

        a = inviter.Frames.Count();
        b = invitee.Frames.Count();
        await invitee.SendAsync(0x000B, [.. U16(inviter.WireUserId), 4, 1, 0, 0, 0], ct);
        await FenceAllAsync(ct, invitee, inviter, observer);
        Assert.Contains(invitee.Frames.Skip(b), f => f.Is(0, 0x01F7));
        Assert.Contains(inviter.Frames.Skip(a), f => f.Is(1, 0x000A));
        Assert.DoesNotContain(inviter.Frames.Skip(a).Concat(invitee.Frames.Skip(b)).Concat(observer.Frames.Skip(c)),
            f => f.Is(0, 0x0080) || f.Is(0, 0x0086));

        await inviter.SendAsync(0x000A, [.. U16(invitee.WireUserId), 4, 0, 0, 0, 0], ct);
        await FenceAllAsync(ct, inviter, invitee);
        Assert.Contains(invitee.Frames.Skip(b), f => f.Is(0, 0x01BC));
        invitee.Dispose();
        var closed = await inviter.ReadUntilAsync(f => f.Is(1, 0x000A), ct);
        Assert.Equal<byte>([0, 0x85, 4, 0, 0, 0, 0], closed.Body);

        await inviter.SendAsync(0x000A, [.. U16(observer.WireUserId), 4, 0, 0, 0, 0], ct);
        await FenceAllAsync(ct, inviter, observer);
        Assert.Equal<byte>([.. U16(inviter.WireUserId), 4],
            Assert.Single(observer.Frames.Skip(c), f => f.Is(0, 0x01BC)).Body);
    }

    [PvfFact]
    public async Task Peer_types_outside_party_do_not_create_an_invitation_and_realtime_is_requester_only()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(null, ct);
        var (leader, member) = await TwoPlayersInTownAsync(server, ct);
        using var first = leader;
        using var second = member;
        var leaderStart = leader.Frames.Count();
        var memberStart = member.Frames.Count();
        await leader.SendAsync(0x000A, [.. U16(member.WireUserId), 3, 64, 0, 0, 0], ct);
        await leader.SendAsync(0x000A, [.. U16(member.WireUserId), 4, 0, 0, 0, 0], ct);
        await member.SendAsync(0x000B, [.. U16(leader.WireUserId), 2, 0, 0, 0, 0], ct);
        await FenceAllAsync(ct, leader, member);
        Assert.DoesNotContain(leader.Frames.Skip(leaderStart), IsParty);
        Assert.DoesNotContain(member.Frames.Skip(memberStart), IsParty);
        Assert.DoesNotContain(leader.Frames.Skip(leaderStart), f => f.Is(0, 0x01BD));
        Assert.DoesNotContain(member.Frames.Skip(memberStart), f => f.Is(0, 0x01BC));

        await FormPartyAsync(leader, member, ct);
        leaderStart = leader.Frames.Count();
        memberStart = member.Frames.Count();
        await member.SendAsync(0x00A6, [], ct);
        await FenceAllAsync(ct, member, leader);
        Assert.DoesNotContain(leader.Frames.Skip(leaderStart), IsParty);
        var answer = Assert.Single(member.Frames.Skip(memberStart), IsParty);
        Assert.True(answer.Is(0, 0x0099));
        Assert.False(leader.IsClosed);
        Assert.False(member.IsClosed);
    }

    [PvfFact]
    public async Task Actual_udp_decoder_dispatcher_observes_authenticated_session_before_selection()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        EndpointProbe? probe = null;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Decorate = services => services.Decorate<IGameSessionEndpointDomainService>((provider, inner) =>
                probe = new EndpointProbe(inner, provider.GetRequiredService<IOnlineUserQueryDomainService>())),
        }, ct);
        var (mid, ticket) = await server.RegisterAndIssueTicketAsync("udp-before-select", ct);
        using var client = await server.ConnectAsync("udp", ct);
        await client.LoginAsync(mid, ticket, ct);
        var start = client.Frames.Count();
        await client.SendAsync(0x0002, [5, 192, 0, 2, 1, 198, 51, 100, 1, 0x79, 0x00, 0xC0, 0x05, 0, 0], ct);
        await client.FenceAsync(ct);
        var observed = Assert.Single(probe!.Observations);
        Assert.Null(observed.Owner.CurrentCharacterId);
        Assert.NotNull(observed.Owner.AccountId);
        Assert.True(observed.Accepted);
        Assert.Equal(new SessionIpv4Address(127, 0, 0, 1), observed.Endpoint.InnerAddress);
        Assert.Equal(observed.Endpoint.InnerAddress, observed.Endpoint.OuterAddress);
        Assert.Equal((ushort)30976, observed.Endpoint.Port);
        Assert.Equal(1500U, observed.Endpoint.Mtu);
        Assert.Equal(0, observed.Endpoint.NatType);
        Assert.Equal(observed.Endpoint, probe.Find(observed.Owner.SessionIdentity));
        Assert.All(client.Frames.Skip(start), frame => Assert.True(frame.Is(1, WireClient.FenceType)));
        Assert.False(client.IsClosed);
    }

    private sealed class EndpointProbe(IGameSessionEndpointDomainService inner,
        IOnlineUserQueryDomainService users) : IGameSessionEndpointDomainService
    {
        internal List<(OnlineUserSnapshot Owner, SessionEndpoint Endpoint, bool Accepted)> Observations { get; } = [];
        public bool TryObserve(GameSessionIdentity session, SessionEndpoint endpoint)
        {
            var owner = users.GetRequired(session.OnlineUserId);
            var accepted = inner.TryObserve(session, endpoint);
            Observations.Add((owner, endpoint, accepted));
            return accepted;
        }
        public SessionEndpoint? Find(GameSessionIdentity session) => inner.Find(session);
    }

    [PvfTheory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Actual_encoder_failure_retries_only_the_failed_exact_target_and_keeps_stage_watermark(int failures)
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        PartyEncoderProbe? probe = null;
        var options = new CharacterizationOptions
        {
            Decorate = services =>
            {
                var original = services.Last(value => value.ServiceType == typeof(IOutboundMessageEncoder));
                services.Remove(original);
                services.AddSingleton<IOutboundMessageEncoder>(provider =>
                {
                    var inner = original.ImplementationInstance as IOutboundMessageEncoder
                        ?? original.ImplementationFactory?.Invoke(provider) as IOutboundMessageEncoder
                        ?? (IOutboundMessageEncoder)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!);
                    return probe = new PartyEncoderProbe(inner,
                        provider.GetRequiredService<IPartyProjectionStateDomainService>(), failures);
                });
            },
        };
        await using var server = await CharacterizationHost.StartAsync(options, ct);
        var (leader, member) = await TwoPlayersInTownAsync(server, ct);
        using var first = leader;
        using var second = member;
        await leader.SendAsync(0x000A, [.. U16(member.WireUserId), 0, 64, 0, 0, 0], ct);
        await FenceAllAsync(ct, leader, member);
        Assert.Contains(member.Frames, frame => frame.Is(0, 7));
        probe!.Enabled = true;
        var leaderStart = leader.Frames.Count();
        var memberStart = member.Frames.Count();
        await member.SendAsync(0x000B, [.. U16(leader.WireUserId), 0, 0, 0, 0, 0], ct);
        await FenceAllAsync(ct, member, leader);
        var produced = leader.Frames.Skip(leaderStart).Concat(member.Frames.Skip(memberStart)).ToArray();
        Assert.Equal(failures == 1 ? 3 : 2, probe.Attempts[probe.Target!.Value]);
        Assert.Equal(failures == 1 ? 2 : 1, Assert.Single(probe.Attempts, value => value.Key != probe.Target).Value);
        Assert.Equal(failures, probe.Thrown);
        Assert.Equal(failures == 1 ? 2 : 0, produced.Count(frame => frame.Is(0, 11)));
        Assert.Equal(failures == 1 ? 1 : 0, produced.Count(frame => frame.Is(0, 8)));
        TestGameplay.Run(() => Assert.Equal(failures == 1 ? probe.Snapshot!.Revision : 0,
            probe.State.StreamOf(probe.Snapshot!.Generation).LatestRevision));
        Assert.False(leader.IsClosed);
        Assert.False(member.IsClosed);
    }

    private sealed class PartyEncoderProbe(IOutboundMessageEncoder inner,
        IPartyProjectionStateDomainService state, int failures) : IOutboundMessageEncoder
    {
        internal bool Enabled { get; set; }
        internal NetworkConnectionId? Target { get; private set; }
        internal PartySnapshot? Snapshot { get; private set; }
        internal IPartyProjectionStateDomainService State { get; } = state;
        internal Dictionary<NetworkConnectionId, int> Attempts { get; } = [];
        internal int Thrown { get; private set; }
        private void Observe(NetworkConnectionContext connection, IEnumerable<IServerNetworkMessage> messages)
        {
            if (!Enabled || messages.OfType<PartyRealtimeMessage>().FirstOrDefault() is not { } realtime) return;
            Snapshot = realtime.Snapshot;
            Target ??= connection.ConnectionId;
            Attempts[connection.ConnectionId] = Attempts.GetValueOrDefault(connection.ConnectionId) + 1;
            if (connection.ConnectionId == Target && Thrown < failures)
            {
                Thrown++;
                throw new IOException("TASK38 actual party encoder failure");
            }
        }
        public byte[] EncodeMessage(NetworkConnectionContext connection, IServerNetworkMessage message)
        {
            var bytes = inner.EncodeMessage(connection, message);
            Observe(connection, [message]);
            return bytes;
        }
        public byte[] EncodeBatch(NetworkConnectionContext connection, IReadOnlyList<IServerNetworkMessage> messages)
        {
            var bytes = inner.EncodeBatch(connection, messages);
            Observe(connection, messages);
            return bytes;
        }
    }

    private static bool IsParty(WireFrame frame) =>
        frame.Is(0, 7) || frame.Is(0, 8) || frame.Is(0, 9) || frame.Is(0, 11) || frame.Is(0, 0x0099);
}
