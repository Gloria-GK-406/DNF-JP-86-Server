using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Initialization;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class ManagedEventConfigurationDomainService(IEnumerable<RegisteredManagedEvent> registered,
    IEventPersistence store, IEventPeriodRuleService periods, IDomainTransactionAccessor transactions)
{
    private static readonly Encoding TextEncoding = new UTF8Encoding(false, true);
    private readonly FrozenDictionary<int, RegisteredManagedEvent> byId = registered.ToFrozenDictionary(e => e.Definition.EventId);

    public ImmutableArray<RegisteredManagedEvent> All { get; } = registered.ToImmutableArray();

    public RegisteredManagedEvent? Find(int eventId) => byId.GetValueOrDefault(eventId);

    public async ValueTask<EventConfiguration> ReadAsync(ManagedEventDefinition definition, CancellationToken ct) =>
        await store.ConfigurationAsync(definition.EventId, ct) ?? definition.InitialConfiguration;

    /// <summary>Whether the GM has saved this event at least once; until then it runs on its initial configuration.</summary>
    public async ValueTask<bool> HasSavedAsync(int eventId, CancellationToken ct) =>
        await store.ConfigurationAsync(eventId, ct) is not null;

    public async ValueTask<ManagedEventEntry> DescribeAsync(RegisteredManagedEvent managedEvent, DateTimeOffset now, CancellationToken ct)
    {
        var c = await ReadAsync(managedEvent.Definition, ct);
        var unavailable = (await CheckAvailabilityAsync(managedEvent, c, ct)).UnavailableReason;
        var status = unavailable is not null ? "unavailable" : periods.Status(c, now).ToString().ToLowerInvariant();
        return new(managedEvent.Definition.EventId, managedEvent.Definition.TypeKey, c.Revision, c.SeasonId, c.Enabled,
            status, c.Title, c.ShortName, c.Description, c.StartNotice, c.EndNotice, c.StartsAt, c.EndsAt,
            unavailable is null, unavailable, c.UpdatedAt, c.UpdatedBy)
        {
            SupportsNewSeason = managedEvent.Definition.SupportsNewSeason,
            DefaultNewSeasonDurationDays = managedEvent.Definition.DefaultNewSeasonDurationDays,
            Parameters = managedEvent.Parameters?.DescribeParameters(c),
        };
    }

    public async ValueTask<bool> IsOpenAsync(RegisteredManagedEvent managedEvent, EventConfiguration configuration,
        DateTimeOffset now, CancellationToken ct) =>
        periods.IsActive(configuration, now)
        && (await CheckAvailabilityAsync(managedEvent, configuration, ct)).UnavailableReason is null;

    public async ValueTask ChangeAsync(RegisteredManagedEvent managedEvent, EventChange change, string actor,
        DateTimeOffset now, CancellationToken ct)
    {
        if (transactions.Current is null || transactions.Current.IsReadOnly)
            throw new InvalidOperationException("Managed event configuration changes require a writable command transaction.");

        await store.AcquireWriteAsync(ct);
        var c = await ReadAsync(managedEvent.Definition, ct);
        if (change.ExpectedRevision != c.Revision) throw new InitializationConflictException();
        var previousSeason = c.SeasonId;

        c = change.Action switch
        {
            "configure" => await ConfigureAsync(managedEvent, c, change, newSeason: false, ct),
            "new-season" when managedEvent.Definition.SupportsNewSeason => await ConfigureAsync(managedEvent, c, change, newSeason: true, ct),
            "enable" or "disable" => await SetEnabledAsync(managedEvent, c, change, now, ct),
            _ => throw new ArgumentException("未知活动操作。"),
        };
        c = c with { Revision = checked(c.Revision + 1), UpdatedAt = now, UpdatedBy = actor };
        if (!await store.SaveAsync(managedEvent.Definition.EventId, change.ExpectedRevision, c, ct))
            throw new InitializationConflictException();
        if (c.SeasonId != previousSeason && managedEvent.SeasonReset is { } reset)
            await reset.ResetSeasonAsync(ct).ConfigureAwait(false);
    }

    private static async ValueTask<EventConfiguration> ConfigureAsync(RegisteredManagedEvent managedEvent, EventConfiguration c,
        EventChange change, bool newSeason, CancellationToken ct)
    {
        var (start, end) = ValidatePeriod(change.StartsAt, change.EndsAt);
        JsonElement? parameters = managedEvent.Parameters is { } capability
            ? capability.ConfigureParameters(change.Parameters)
            : change.Parameters is null ? c.Parameters : throw new ArgumentException("该活动不支持专属参数。");

        if (!newSeason && managedEvent.ConfigurationConstraint is { } constraint)
            await constraint.ValidatePeriodChangeAsync(c, start, end, ct);

        c = WithDisplayText(c, change.Title, change.ShortName, change.Description, change.StartNotice, change.EndNotice)
            with { StartsAt = start, EndsAt = end, Parameters = parameters };
        return newSeason ? StartNewSeason(c) : c;
    }

    private static EventConfiguration StartNewSeason(EventConfiguration c) =>
        c with { SeasonId = Guid.NewGuid().ToString("N"), Enabled = false, State = null };

    private static async ValueTask<EventConfiguration> SetEnabledAsync(RegisteredManagedEvent managedEvent, EventConfiguration c,
        EventChange change, DateTimeOffset now, CancellationToken ct)
    {
        var presetDays = change.Action == "enable" ? managedEvent.Definition.DefaultNewSeasonDurationDays : null;
        if (change.Title is not null || change.ShortName is not null || change.Description is not null
            || change.StartNotice is not null || change.EndNotice is not null || change.Parameters is not null
            || (presetDays is null && (change.StartsAt is not null || change.EndsAt is not null)))
            throw new ArgumentException("启停操作不能携带配置字段。");
        if (change.Action == "disable") return c with { Enabled = false };

        if (presetDays is { } days)
        {
            if (c.Enabled) throw new ArgumentException("活动已启用，请先停用再开启新期次。");
            var startsAt = change.StartsAt;
            var endsAt = change.EndsAt;
            if (startsAt is null && endsAt is null)
            {
                var useConfiguredPeriod = c.State is null && c.EndsAt > now;
                startsAt = useConfiguredPeriod ? c.StartsAt : now;
                endsAt = useConfiguredPeriod ? c.EndsAt : now.AddDays(days);
            }
            var (start, end) = ValidatePeriod(startsAt, endsAt);
            c = StartNewSeason(c) with { StartsAt = start, EndsAt = end };
        }

        var hasPeriod = c.StartsAt is not null && c.EndsAt is not null;
        var availability = await CheckAvailabilityAsync(managedEvent, c, ct, prepareState: hasPeriod);
        if (availability.UnavailableReason is { } reason)
            throw new ArgumentException($"活动规则不可用：{reason}");
        if (!hasPeriod)
            throw new ArgumentException("请先配置活动有效期。");
        return c with { Enabled = true, State = availability.StateToFreeze ?? c.State };
    }

    private static ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(RegisteredManagedEvent managedEvent,
        EventConfiguration configuration, CancellationToken ct, bool prepareState = false) =>
        managedEvent.Activation?.CheckAvailabilityAsync(configuration, prepareState, ct)
        ?? ValueTask.FromResult(new ManagedEventAvailability(null));

    internal static void ValidateInitialConfiguration(EventConfiguration c)
    {
        if (c.Revision != 0 || string.IsNullOrWhiteSpace(c.SeasonId))
            throw new ArgumentException("Initial managed event configuration must have revision zero and a season.");
        if (c.Enabled || c.StartsAt is not null || c.EndsAt is not null)
            ValidatePeriod(c.StartsAt, c.EndsAt);
        WithDisplayText(c, c.Title, c.ShortName, c.Description, c.StartNotice, c.EndNotice);
    }

    private static (DateTimeOffset Start, DateTimeOffset End) ValidatePeriod(DateTimeOffset? startsAt, DateTimeOffset? endsAt)
    {
        if (startsAt is not { } start || endsAt is not { } end || start >= end
            || start.ToUnixTimeSeconds() < 0 || end.ToUnixTimeSeconds() > uint.MaxValue)
            throw new ArgumentException("活动有效期必须为完整且递增的时间范围。");
        return (start, end);
    }

    private static EventConfiguration WithDisplayText(EventConfiguration c, string? title, string? shortName,
        string? description, string? startNotice, string? endNotice) =>
        c with
        {
            Title = Text(title, 1, 80),
            ShortName = Text(shortName, 1, 40),
            Description = Text(description, 0, 1000),
            StartNotice = Text(startNotice, 0, 200),
            EndNotice = Text(endNotice, 0, 200),
        };

    private static string Text(string? value, int min, int max)
    {
        var trimmed = value?.Trim();
        if (trimmed is null || trimmed.Length < min || trimmed.Length > max || trimmed.Contains('\0'))
            throw new ArgumentException("活动展示字段缺失或长度无效。");
        try { _ = TextEncoding.GetByteCount(trimmed); }
        catch (EncoderFallbackException error) { throw new ArgumentException("活动文案包含无效字符。", error); }
        return trimmed;
    }
}
