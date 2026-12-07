using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events.Features.HotDeal;

internal static class HotDealRegistration
{
    internal static void AddHotDeal(this IServiceCollection services, IConfiguration configuration)
    {
        var offers = configuration.GetSection("HotDeal:Offers").Get<HotDealOffer[]>() ?? [];
        Array.Sort(offers, (left, right) => left.StartsAt.CompareTo(right.StartsAt));
        for (var index = 0; index < offers.Length; index++)
        {
            var offer = offers[index];
            if (offer.StartsAt <= DateTimeOffset.UnixEpoch || offer.EndsAt <= offer.StartsAt
                || offer.StartsAt.Ticks % TimeSpan.TicksPerSecond != 0 || offer.EndsAt.Ticks % TimeSpan.TicksPerSecond != 0
                || offer.ItemId <= 0 || offer.Quantity <= 0 || offer.Hearts <= 0 || offer.Stock <= 0 || offer.Gold <= 0
                || string.IsNullOrWhiteSpace(offer.Name) || offer.Name.Length > 40 || offer.Name.Any(char.IsControl)
                || index > 0 && offers[index - 1].EndsAt > offer.StartsAt)
                throw new InvalidOperationException("HotDeal offers require distinct, non-overlapping windows and positive sale terms.");
        }

        services.AddSingleton(new HotDealSchedule(configuration.GetValue<bool>("HotDeal:Enabled") ? offers : [],
            configuration.GetValue<bool>("HotDeal:NativePanelEnabled")));
        services.AddSingleton<IHotDealDomainService, HotDealDomainService>();
        services.AddManagedEvent<HotDealEvent>();
    }
}

internal sealed class HotDealEvent(HotDealSchedule schedule)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    public static ManagedEventDefinition Definition { get; } = new(10540, "hot-deal",
        new(0, "first", false, "限时特卖", "限时特卖", "在暗黑城广场开放特惠专员和限量兑换。", "", "", null, null),
        SupportsNewSeason: false);

    internal static string ActivationId(EventConfiguration configuration) =>
        configuration.State?.GetString() ?? Definition.InitialConfiguration.SeasonId;

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        ValueTask.FromResult(new ManagedEventAvailability(null, prepareState && !configuration.Enabled
            ? JsonSerializer.SerializeToElement(Guid.NewGuid().ToString("N")) : null));

    public EventInfo[] ProjectInfo(EventConfiguration configuration)
    {
        var info = Definition.DetailedInfo(configuration, "");
        return schedule.NativePanelEnabled && schedule.Offers.Count != 0
            ? [info with { EventId = 2290, LinkKey = "hot deal event window/0/0" }]
            : [info];
    }
}

internal sealed record HotDealSchedule(IReadOnlyList<HotDealOffer> Offers, bool NativePanelEnabled)
{
    internal HotDealOffer? At(DateTimeOffset now) => Offers.SingleOrDefault(offer => offer.StartsAt <= now && now < offer.EndsAt);
}

internal sealed record HotDealOffer(DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Name,
    int ItemId, int Quantity, int Hearts, int Gold, int Stock)
{
    internal long Slot => StartsAt.ToUnixTimeSeconds();

    internal string QuoteCode(string activationId)
    {
        var terms = FormattableString.Invariant(
            $"{activationId}/{Slot}/{EndsAt.ToUnixTimeSeconds()}/{ItemId}/{Quantity}/{Hearts}/{Gold}/{Stock}");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(terms)))[..12];
    }
}
