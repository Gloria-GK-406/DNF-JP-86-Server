using System.Buffers.Binary;
using System.Text.Json;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Initialization;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Rental;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.OnlineUsers;
using Dfo.Server.Data.World;
using Dfo.Server.GameServer;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

/// <summary>Maps scenario inputs to the current management, entry and protocol APIs.</summary>
internal sealed partial class ManagedEventBaselineHost : IAsyncDisposable
{
    public static readonly DateTimeOffset At = new(2035, 6, 12, 9, 0, 0, TimeSpan.FromHours(8));
    public const int Job = 1;
    private const int TownPort = 21011;
    private const int DuelPort = 21012;
    private const int RaidPort = 21013;
    private readonly string directory;
    private readonly GmTestHost host;
    private readonly ScenarioClock clock;
    private readonly RecordedOutbound outbound;
    private readonly AttendanceContent attendanceContent;
    private OnlineUserSnapshot? user;
    private SelectedSessionIdentity? session;
    private IReadOnlyDictionary<string, int> ids = null!;

    private ManagedEventBaselineHost(string directory, GmTestHost host, ScenarioClock clock, RecordedOutbound outbound,
        AttendanceContent attendanceContent)
    {
        this.directory = directory;
        this.host = host;
        this.clock = clock;
        this.outbound = outbound;
        this.attendanceContent = attendanceContent;
    }

    private IServiceProvider Services => host.Services;
    private T Get<T>() where T : notnull => Services.GetRequiredService<T>();
    private IEventManagementDomainService Management => Get<IEventManagementDomainService>();
    private SelectedSessionIdentity Session => session ?? throw new InvalidOperationException("Connect a player first.");
    private NetworkConnectionContext Connection => user!.Connection;
    public DateTimeOffset Now { get => clock.Now; set => clock.Now = value; }

    public static async Task<ManagedEventBaselineHost> StartAsync(bool joustAvailable = true, bool raidChannel = true,
        Action<IServiceCollection>? configureServices = null, string? realArchive = null,
        IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var directory = GmTestHost.NewDirectory();
        var clock = new ScenarioClock();
        var attendanceContent = new AttendanceContent();
        RecordedOutbound? capture = null;
        GmTestHost? host = null;
        try
        {
            // An existing path takes precedence over the environment. Any archive read indicates
            // missing fixture content and must fail without opening a developer's archive.
            var archive = Path.Combine(directory, "unused.pvf");
            await File.WriteAllBytesAsync(archive, []);
            var configuration = Channels(raidChannel);
            configuration["Pvf:ArchivePath"] = realArchive ?? archive;
            if (overrides is not null)
                foreach (var (key, value) in overrides) configuration[key] = value;
            host = await GmTestHost.StartAsync(directory: directory, clock: clock, configuration: configuration,
                realContent: realArchive is not null,
                configureServices: services =>
                {
                    services.AddSingleton<IWeeklyAttendanceDefinitionSource>(attendanceContent);
                    services.AddSingleton<IJoustDefinitionSource>(new JoustContent(joustAvailable));
                    if (realArchive is null)
                    {
                        services.AddSingleton<IDungeonDefinitionSource, DungeonContent>();
                        services.AddSingleton<ICharacterSkillPointDomainService, SkillPoints>();
                    }
                    services.AddSingleton<IQuestDefinitionSource, QuestContent>();
                    services.AddSingleton<ICharacterCurrentStateQueryDomainService>(sp =>
                        new CharacterContent(clock, sp.GetRequiredService<IChannelEntryDomainService>(),
                            realArchive is null ? null : sp.GetRequiredService<IEventPlayerProjectionDomainService>()));
                    services.AddSingleton<IDungeonSecretShopContentSource>(TestRequired.NoSecretShops);
                    services.AddSingleton<ILuckyStarRentalContentSource, NoLuckyStarRewards>();
                    services.AddSingleton<IExperienceCalculationDomainService, ClearExperience>();
                    services.AddSingleton<IGuildRedPacketRuleSource, NoGuildContributions>();
                    services.AddSingleton(new ChannelListenerOptions(raidChannel ? [TownPort, DuelPort, RaidPort] : [TownPort, DuelPort], false));
                    // The synthetic fixture has no archive. The real-content path uses the startup
                    // that prepares room drops and character data before an event dungeon can open.
                    if (realArchive is null)
                        services.Remove(services.Single(item => item.ServiceType == typeof(IHostedService)
                            && item.ImplementationType == typeof(GameServerStartupService)));
                    // The test advances the clock and drains the real subscribers at explicit boundaries.
                    foreach (var item in services.Where(item => item.ServiceType == typeof(IHostedService)
                        && (item.ImplementationType == typeof(DomainEventHostedService)
                            || item.ImplementationType == typeof(ScheduledTaskHostedService)
                            || item.ImplementationFactory?.Method.DeclaringType?.GenericTypeArguments.Contains(typeof(JoustMaintenanceService)) == true)).ToArray())
                        services.Remove(item);
                    capture = RecordedOutbound.AddTo(services);
                    configureServices?.Invoke(services);
                });
            var fixture = new ManagedEventBaselineHost(directory, host, clock, capture!, attendanceContent);
            await fixture.Get<ICommandBus>().SendInternalAsync(new InitializeManagedEventsCommand(),
                new(GameplayCallSource.StartupRecovery, GameplayCallChain.NewRoot(GameplayCallSource.StartupRecovery),
                    "test:managed-event-baseline"), default);
            var registered = (await fixture.Management.ListAsync(At, default)).Entries;
            fixture.ids = registered.ToDictionary(e => e.Type, e => e.EventId, StringComparer.Ordinal);
            var missing = ManagedEvents.RecordedTypes.Except(fixture.ids.Keys, StringComparer.Ordinal).ToArray();
            Assert.True(missing.Length == 0,
                $"Recorded managed events are no longer registered: {string.Join(", ", missing)}. "
                + $"Update the affected recording scenarios before regenerating: {ManagedEvents.RegenerateCommand}");
            var outsideRecording = registered.Where(entry => !ManagedEvents.RecordedTypes.Contains(entry.Type, StringComparer.Ordinal)
                && (entry.Enabled || entry.Revision != 0)).Select(entry => entry.Type).ToArray();
            Assert.True(outsideRecording.Length == 0,
                $"Managed events outside the recording must remain factory-off (disabled, revision zero): {string.Join(", ", outsideRecording)}. "
                + "Keep the initial configuration disabled or explicitly extend the recording scenarios for the intentional default change. "
                + $"Then regenerate and review the diff: {ManagedEvents.RegenerateCommand}");
            return fixture;
        }
        catch
        {
            await ReleaseAsync(host, directory);
            throw;
        }
    }

    public Task SeedPlayerAsync() => GmTestPlayers.SeedAsync(host);

    public async Task ConnectPlayerAsync(bool duel = false, int account = 1, int? characterId = null)
    {
        if (session is { } previous) GmTestPlayers.Cleanup(host, previous);
        var port = duel ? DuelPort : TownPort;
        user = await GmTestPlayers.ConnectAsync(host, account, port);
        session = GmTestPlayers.Publish(host, user, account, characterId ?? account, port);
    }

    private Task<T> WriteAsync<T>(Func<ValueTask<T>> call) =>
        TestGameplay.RunAsync(Services, () => TestUseCase.RunAsync(Services, call));

    public static EventEdit Edit(string activity) => Edit(activity, activity switch
    {
        ManagedEvents.Drop => new EventParameter.DropRates(new Dictionary<string, int> { ["world"] = 3 }),
        ManagedEvents.Lucky => new EventParameter.LuckyJobs(true),
        _ => null,
    });

    public static EventEdit Edit(string activity, EventParameter? parameter) =>
        new(activity, "活动", "基线说明", "开始", "结束", At.AddDays(-1), At.AddDays(1), parameter);

    public async Task<EventState> ReadAsync(string activity)
    {
        var entry = (await Management.ListAsync(Now, default)).Entries.Single(e => e.EventId == ids[activity]);
        return StateOf(entry);
    }

    private static EventState StateOf(ManagedEventEntry entry) =>
        new(entry.Revision, entry.Enabled, entry.Status, entry.SeasonId);

    private EventChange Change(string activity, EventOperation operation, long revision, EventEdit? edit,
        EventParameter? extra = null)
    {
        var action = operation switch
        {
            EventOperation.Configure => "configure",
            EventOperation.Enable => "enable",
            EventOperation.Disable => "disable",
            EventOperation.NewPeriod => "new-season",
            EventOperation.Unknown => "unknown",
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };
        JsonElement? parameters = (extra ?? edit?.Parameter) switch
        {
            EventParameter.DropRates rates => JsonSerializer.SerializeToElement(rates.Values),
            EventParameter.LuckyJobs jobs => JsonSerializer.SerializeToElement(new { allJobs = jobs.AllJobs, jobs = jobs.Jobs }),
            _ => null,
        };
        return new(ids[activity], revision, action, edit?.Title, edit?.ShortName, edit?.Description,
            edit?.StartNotice, edit?.EndNotice, edit?.Start, edit?.End, parameters);
    }

    public async Task<EventOutcome> ApplyAsync(string activity, EventOperation operation, EventEdit? edit = null,
        long? expectedRevision = null, EventParameter? extra = null)
    {
        var change = Change(activity, operation, expectedRevision ?? (await ReadAsync(activity)).Revision, edit, extra);
        string result;
        string? message = null;
        try
        {
            await WriteAsync(() => Management.ChangeAsync(change, "baseline", Now, default));
            result = "ok";
        }
        catch (InitializationConflictException error)
        {
            result = "conflict";
            message = error.Message;
        }
        catch (ArgumentException error)
        {
            result = "rejected";
            message = error.Message;
        }
        return new(result, message, await ReadAsync(activity));
    }

    public async Task SetAsync(string activity, EventOperation operation, EventEdit? edit = null)
    {
        var outcome = await ApplyAsync(activity, operation, edit);
        Assert.True(outcome.Result == "ok", $"{activity} {operation}: {outcome.Message}");
    }

    public async Task ConfigureAllClosedAsync()
    {
        foreach (var activity in ManagedEvents.RecordedTypes)
        {
            await SetAsync(activity, EventOperation.Configure, Edit(activity));
            await SetAsync(activity, EventOperation.Disable);
        }
    }

    public async Task RecordClearProgressAsync(int repeat = 1)
    {
        for (var i = 0; i < repeat; ++i)
            Assert.True(await WriteAsync(() => Get<IWeeklyAttendanceDomainService>().RecordClearAsync(
                new(1), Guid.NewGuid(), 1, 86, Now, default)));
    }

    public static IReadOnlyDictionary<string, int> UniformRates(int value) =>
        DropDrawEntries.All.ToDictionary(DropDrawEntries.KeyOf, _ => value, StringComparer.Ordinal);

    public async Task<IReadOnlyList<string>> GameplayParametersAsync()
    {
        var consumes = await Get<IFatigueConsumptionQuery>().ShouldConsumeAsync(default);
        var rates = await Get<IDropDrawMultiplierDomainService>().CurrentAsync(default);
        var entries = DropDrawEntries.All.OrderBy(DropDrawEntries.KeyOf, StringComparer.Ordinal)
            .Select(entry => FormattableString.Invariant($"{DropDrawEntries.KeyOf(entry)}={rates.For(entry)}"));
        return [$"consume-fatigue={consumes}", string.Join(" ", entries)];
    }

    public Task SeedJoustRoundAsync() => WriteAsync(async () =>
    {
        var rules = Get<IJoustRuleService>();
        var schedule = rules.NormalizeConfiguration(null);
        var start = rules.CurrentStart(schedule.Schedule, Now);
        Assert.NotNull(start);
        var definition = (await rules.DefinitionAsync(default)).Definition;
        Assert.NotNull(definition);
        var configuration = await Get<IEventPersistence>().ConfigurationAsync(ids[ManagedEvents.Joust], default);
        Assert.NotNull(configuration);
        // Production maintenance rolls a random bracket. Save a fixed-seed bracket so every wire byte is comparable.
        var round = rules.CreateRound(configuration.SeasonId, start.Value, schedule, definition, seed: 86);
        await Get<IJoustPersistence>().SaveRoundAsync(round, default);
        return true;
    });

    private IReadOnlyList<byte[]> Encode(IServerNetworkMessage message)
    {
        var registration = Services.GetServices<ServerMessageEncoderRegistration>().Single(r => r.MessageType == message.GetType());
        return ((IServerMessageEncoder)Services.GetRequiredService(registration.EncoderType)).Encode(message);
    }

    private static ushort Opcode(byte[] frame) => BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1));

    private static string FrameLine(int position, byte[] frame) =>
        FormattableString.Invariant($"{position:D2} {frame[0]}:{Opcode(frame):X4} {Convert.ToHexString(frame)}");

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (session is { } current) GmTestPlayers.Cleanup(host, current);
        }
        finally
        {
            await ReleaseAsync(host, directory);
        }
    }

    private static async Task ReleaseAsync(GmTestHost? host, string directory)
    {
        if (host is not null) await host.DisposeAsync();

        // Read-only transactions use a separate pool for the same database.
        var connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(directory, "test.db") };
        using var readWrite = new SqliteConnection(connectionString.ToString());
        SqliteConnection.ClearPool(readWrite);
        connectionString.Mode = SqliteOpenMode.ReadOnly;
        using var readOnly = new SqliteConnection(connectionString.ToString());
        SqliteConnection.ClearPool(readOnly);

        try { await TestDirectory.DeleteAsync(directory); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    private sealed class ScenarioClock : TimeProvider
    {
        private long utcTicks = At.UtcTicks;
        public DateTimeOffset Now
        {
            get => GetUtcNow();
            set => Interlocked.Exchange(ref utcTicks, value.UtcTicks);
        }
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref utcTicks), TimeSpan.Zero);
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Interlocked.Read(ref utcTicks);
    }

    private static Dictionary<string, string?> Channels(bool raidChannel)
    {
        var channels = new Dictionary<string, string?>
        {
            ["Channel:Channels:0:Id"] = "11", ["Channel:Channels:0:Name"] = "Town", ["Channel:Channels:0:Port"] = "21011",
            ["Channel:Channels:1:Id"] = "12", ["Channel:Channels:1:Name"] = "Duel", ["Channel:Channels:1:Port"] = "21012",
            ["Channel:Channels:1:LoginEnvironment"] = "13",
        };
        if (raidChannel)
        {
            channels["Channel:Channels:2:Id"] = "13";
            channels["Channel:Channels:2:Name"] = "Raid";
            channels["Channel:Channels:2:Port"] = "21013";
            channels["Channel:Channels:2:LoginEnvironment"] = "23";
        }
        return channels;
    }

    public void SetAttendanceDefinition(int? requiredClears) => attendanceContent.RequiredClears = requiredClears;

    private sealed class AttendanceContent : IWeeklyAttendanceDefinitionSource
    {
        public int? RequiredClears { get; set; } = 4;

        public ValueTask<WeeklyAttendanceDefinition> ReadAsync(CancellationToken ct) =>
            RequiredClears is { } clears
                ? ValueTask.FromResult(new WeeklyAttendanceDefinition("fixture", clears, 44, 12,
                    Enumerable.Range(1, 12).Select(week => new AttendanceReward(week, 3, week)).ToArray(),
                    [new(4, 3033, 2), new(8, 3034, 1), new(11, 3035, 1)]))
                : throw new InvalidDataException("fixture attendance definition unavailable");
    }

    private sealed class DungeonContent : IDungeonDefinitionSource
    {
        public ValueTask<DungeonDefinition?> GetAsync(int id, CancellationToken ct) =>
            ValueTask.FromResult<DungeonDefinition?>(id == 1 ? new(1, "fixture", 80, true, [], 86) : null);
    }

    private sealed class NoLuckyStarRewards : ILuckyStarRentalContentSource
    {
        public LuckyStarRentalCatalog Load() => new(100, 0, 0, new HashSet<int>(), []);
        public ValueTask<int?> RentPointsAsync(int item, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlySet<byte>?> UsableJobsAsync(int item, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class JoustContent(bool available) : IJoustDefinitionSource
    {
        public ValueTask<JoustDefinition> ReadAsync(CancellationToken ct)
        {
            if (!available) throw new InvalidDataException("fixture PVF unavailable");
            static JoustItem Item(int id) => new(id, $"币{id}", null)
            {
                GrantTemplate = new() { ItemId = id, IsPile = true, LegacyKind = 3, Type = Dfo.Server.Data.Inventory.ItemTraits.Material },
            };
            return ValueTask.FromResult(new JoustDefinition("fixture", 17, 1000,
                [Item(490002916), Item(490700609)], Item(490002916), Item(490002925),
                Enumerable.Range(0, 12).Select(i => new JoustKnight(i, $"骑士{i}", 0, [], [])).ToArray()));
        }
    }
}
