using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class ManagedEventExtensionTests
{
    private const int DungeonId = 29001;
    private const ushort Marker = 0xF007;

    [Fact]
    public async Task Treasure_city_calendar_is_sent_on_selection_and_tracks_online_toggles()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices:
            ManagedEventBaselineHost.RegisterIsolatedSelection);
        var activity = Assert.Single((await server.ListAsGmAsync()).Entries, entry => entry.Type == "treasure-city-exchange");
        Assert.False(activity.Enabled);
        await Change(new(activity.EventId, 0, "configure", activity.Title, activity.ShortName, activity.Description,
            "", "", server.Now.AddHours(-1), server.Now.AddHours(1)));
        await Change(new(activity.EventId, 1, "enable"));
        await server.SeedPlayerAsync();
        await server.SelectCharacterAsync();
        AssertOpenCalendar();

        await Change(new(activity.EventId, 2, "disable"));
        Assert.DoesNotContain(Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>()).Information,
            entry => entry.EventId == activity.EventId);
        await Change(new(activity.EventId, 3, "enable"));
        AssertOpenCalendar();

        void AssertOpenCalendar()
        {
            var row = Assert.Single(Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>()).Information,
                entry => entry.EventId == activity.EventId);
            Assert.True(row.HasDetail);
            Assert.Equal("壕罐的财宝之城", row.Title);
            Assert.Contains(server.SelectedFrames, frame => frame[0] == 0
                && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x006C
                && frame.AsSpan().IndexOf(Encoding.UTF8.GetBytes(row.Title)) >= 0);
        }

        async Task Change(EventChange change)
        {
            using var response = await server.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        }
    }

    [Fact]
    public async Task Friendship_hell_is_configurable_and_projects_only_during_its_open_period()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton<IItemPlacementDefinitionSource, FriendshipContent>();
        });
        var activity = Assert.Single((await server.ListAsGmAsync()).Entries, entry => entry.Type == "friendship-hell");
        Assert.False(activity.Enabled);
        await Change(new(activity.EventId, 0, "configure", activity.Title, activity.ShortName, activity.Description,
            "", "", server.Now.AddHours(-1), server.Now.AddHours(1), null));
        await Change(new(activity.EventId, 1, "enable"));
        await server.SeedPlayerAsync();
        await server.SelectCharacterAsync();
        Assert.Contains(Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>()).Information,
            info => info.EventId == activity.EventId && info.Title == activity.Title);

        var beforeToggle = server.SelectedFrames.Count;
        await Change(new(activity.EventId, 2, "disable"));
        Assert.DoesNotContain(Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>()).Information,
            info => info.EventId == activity.EventId);
        await Change(new(activity.EventId, 3, "enable"));
        Assert.Contains(Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>()).Information,
            info => info.EventId == activity.EventId);
        Assert.DoesNotContain(server.SelectedFrames.Skip(beforeToggle), frame => frame[0] == 0
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == GameProtocol.ActivityNpcDisplayType);

        async Task Change(EventChange change)
        {
            using var response = await server.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        }
    }

    private sealed class FriendshipContent : IItemPlacementDefinitionSource
    {
        public ValueTask<ItemPlacement?> GetAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<ItemPlacement?>(itemId == 490000707
                ? new(3, 1000, new(BusinessInventorySpace.Material, 0, 55)) { ItemId = itemId }
                : null);
    }

    [Fact]
    public async Task A_declaration_and_participant_extend_management_entry_and_refresh()
    {
        var trace = new ConcurrentQueue<ManagedEventClientContext>();
        var definition = SampleEvent.Definition;
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton(trace);
            services.AddManagedEvent<SampleEvent>();
            services.AddManagedEventClientParticipant<SampleParticipant>(
                new(ManagedEventClientAnchor.EntryAfterInformation, 5),
                new(ManagedEventClientAnchor.RefreshAfterInformation, 5));
        });

        var initial = Entry(await server.ListAsGmAsync());
        Assert.Equal(definition.TypeKey, initial.Type);
        Assert.False(initial.Enabled);
        Assert.Equal(1, initial.Parameters!.Value.GetInt32());

        EventChange Configure(long revision, int parameter) => new(definition.EventId, revision, "configure",
            "Sample event", "Sample", "", "", "", server.Now.AddHours(-1), server.Now.AddHours(1), JsonSerializer.SerializeToElement(parameter));

        using (var invalid = await server.ChangeAsGmAsync(Configure(0, 9)))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(0, Entry(await server.ListAsGmAsync()).Revision);

        await Change(Configure(0, 3));
        var configured = Entry(await server.ListAsGmAsync());
        Assert.Equal(1, configured.Revision);
        Assert.Equal(3, configured.Parameters!.Value.GetInt32());
        Assert.False(configured.Enabled);

        await Change(new(definition.EventId, 1, "enable"));
        Assert.Equal("active", Entry(await server.ListAsGmAsync()).Status);

        await server.SeedPlayerAsync();
        await server.SelectCharacterAsync();
        AssertFrameOrder(server.SelectedMessages, parameter: 3);
        AssertMarkerOnWire(server.SelectedFrames, state: 1);
        var entry = Assert.IsType<ManagedEventClientContext.Entry>(Assert.Single(trace));
        Assert.Equal(server.PlayerConnection, entry.Session.ConnectionId);

        await Change(Configure(2, 4));
        AssertFrameOrder(server.SelectedMessages, parameter: 4);
        AssertMarkerOnWire(server.SelectedFrames, state: 2);
        var refresh = Assert.IsType<ManagedEventClientContext.Refresh>(trace.Last());
        Assert.Equal(entry.Session, refresh.Session);
        Assert.Equal(definition.EventId, Assert.IsType<EventRefreshReason.ConfigurationChanged>(refresh.Reason).EventId);

        await Change(new(definition.EventId, 3, "disable"));
        var disabled = Entry(await server.ListAsGmAsync());
        Assert.False(disabled.Enabled);
        Assert.Equal("disabled", disabled.Status);
        AssertFrameOrder(server.SelectedMessages, parameter: null);
        Assert.DoesNotContain(server.SelectedMessages, message => message is FatigueAccelerationStateMessage state && state.Value == Marker);

        async Task Change(EventChange change)
        {
            using var response = await server.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        }
    }

    private static ManagedEventEntry Entry(ManagedEventList list) =>
        Assert.Single(list.Entries, entry => entry.EventId == SampleEvent.Definition.EventId);

    private static void AssertFrameOrder(IReadOnlyList<GameStateSynchronizationMessage> messages, int? parameter)
    {
        var calendar = Assert.Single(messages.OfType<EventInformationMessage>());
        var dungeon = Assert.Single(messages.OfType<ScheduledDungeonStateMessage>(), message => message.State.DungeonId == DungeonId);
        Assert.Equal(parameter is not null, dungeon.State.Open);
        var sample = calendar.Information.Where(info => info.EventId == SampleEvent.Definition.EventId);
        if (parameter is null)
        {
            Assert.Empty(sample);
            return;
        }

        Assert.Equal($"Sample {parameter}", Assert.Single(sample).Title);
        var ordered = messages.ToList();
        var afterCalendar = ordered.IndexOf(calendar) + 1;
        var marker = Assert.IsType<FatigueAccelerationStateMessage>(ordered[afterCalendar]);
        Assert.Equal(Marker, marker.Value);
        Assert.True(afterCalendar < ordered.IndexOf(dungeon));
    }

    private static void AssertMarkerOnWire(IReadOnlyList<byte[]> frames, byte state) =>
        Assert.Single(frames, frame => frame[0] == 0 && frame[1] == 0xEB && frame[2] == 0x01
            && frame.AsSpan()[^3..].SequenceEqual([(byte)(Marker & 0xFF), (byte)(Marker >> 8), state]));

    private sealed class SampleEvent : IManagedEventDeclaration, IManagedEventParameters, IManagedEventDynamicSurface
    {
        public static ManagedEventDefinition Definition { get; } = new(29000, "sample-event",
            new(0, "initial", false, "Sample event", "Sample", "", "", "", null, null)
            {
                Parameters = JsonSerializer.SerializeToElement(1),
            }, SupportsNewSeason: false)
        {
            ControlledContent = new() { Dungeons = [DungeonId] },
            ScheduledTargets = new() { DungeonOrder = 90 },
            Calendar = [new()],
        };

        public JsonElement ConfigureParameters(JsonElement? submitted) =>
            submitted is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out var number) && number is >= 1 and <= 5
                ? value : throw new ArgumentException("Sample parameter must be an integer from 1 through 5.");

        public JsonElement? DescribeParameters(EventConfiguration configuration) => configuration.Parameters;

        public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared) =>
            [declared[0] with { Title = $"Sample {configuration.Parameters!.Value.GetInt32()}" }];
    }

    private sealed class SampleParticipant(IEventManagementDomainService events, ConcurrentQueue<ManagedEventClientContext> trace)
        : IManagedEventClientParticipant
    {
        public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
            ManagedEventClientContext context, CancellationToken ct)
        {
            trace.Enqueue(context);
            if (!await events.IsOpenAsync<SampleEvent>(context.At, ct)) return [];

            var (anchor, state) = context.Moment switch
            {
                ManagedEventClientMoment.Entry => (ManagedEventClientAnchor.EntryAfterInformation, (byte)1),
                ManagedEventClientMoment.Refresh => (ManagedEventClientAnchor.RefreshAfterInformation, (byte)2),
                _ => throw new ArgumentOutOfRangeException(nameof(context)),
            };
            return [new(anchor, [new FatigueAccelerationStateMessage(Marker, state)])];
        }
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    internal async Task<ManagedEventList> ListAsGmAsync()
    {
        csrf ??= await host.SignInAsync();
        return (await host.Client.GetFromJsonAsync<ManagedEventList>("/api/gm/v1/events"))!;
    }

    internal async Task<HttpResponseMessage> ChangeAsGmAsync(EventChange change)
    {
        csrf ??= await host.SignInAsync();
        outbound.Clear();
        return await host.PostAsync("/api/gm/v1/events", csrf, change);
    }

    internal ValueTask<int> DrainConfigurationRefreshAsync() =>
        Get<DomainEventDispatcher>().DrainOnceAsync("managed-event.refresh");

    internal IReadOnlyList<GameStateSynchronizationMessage> SelectedMessages =>
        outbound.MessagesFor(Connection.ConnectionId).OfType<GameStateSynchronizationMessage>().ToArray();
}
