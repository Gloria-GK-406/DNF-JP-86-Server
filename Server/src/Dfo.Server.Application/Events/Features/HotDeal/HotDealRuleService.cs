using System.Security.Cryptography;
using System.Text;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Events.Features.HotDeal;

internal sealed class HotDealRuleService(HotDealRuleService.Settings settings, ITownDefinitionSource towns)
{
    private const int HeartItemId = 490003226;
    internal const int EntranceNpcId = 20110;
    internal static TownNpcPlacement EntranceNpc { get; } = new(2, 2, new(1100, 190) { NpcId = EntranceNpcId }, FacesLeft: true);

    internal bool Enabled => settings.Offers.Count > 0;
    internal bool NativePanelEnabled => Enabled && settings.NativePanelEnabled;

    internal static Settings ReadSettings(IConfiguration configuration)
    {
        var offers = configuration.GetSection("HotDeal:Offers").Get<HotDealOffer[]>() ?? [];
        Array.Sort(offers, (left, right) => left.StartsAt.CompareTo(right.StartsAt));
        for (var index = 0; index < offers.Length; index++)
        {
            var offer = offers[index];
            if (!offer.IsValidAfter(index > 0 ? offers[index - 1] : null))
                throw new InvalidOperationException("HotDeal offers require distinct, non-overlapping windows and positive sale terms.");
        }

        return new(configuration.GetValue<bool>("HotDeal:Enabled") ? Array.AsReadOnly(offers) : [],
            configuration.GetValue<bool>("HotDeal:NativePanelEnabled"));
    }

    internal HotDealSale? SaleAt(DateTimeOffset now, string activationId)
    {
        var offer = settings.Offers.SingleOrDefault(offer => offer.IsOnSaleAt(now));
        if (offer is null) return null;

        var slot = offer.StartsAt.ToUnixTimeSeconds();
        var terms = FormattableString.Invariant(
            $"{activationId}/{slot}/{offer.EndsAt.ToUnixTimeSeconds()}/{offer.ItemId}/{offer.Quantity}/{offer.Hearts}/{offer.Gold}/{offer.Stock}");
        var code = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(terms)))[..12];
        return new(activationId, slot, code, offer.EndsAt, offer.Name, new(offer.ItemId, offer.Quantity),
            HeartItemId, offer.Hearts, offer.Gold, offer.Stock);
    }

    internal bool OwnsShop(int npcId) => npcId == EntranceNpcId;
    internal bool IsEntranceArea(byte townId, byte areaId) => townId == EntranceNpc.TownId && areaId == EntranceNpc.AreaId;

    internal async ValueTask<bool> CanPlaceEntranceNpcAsync(CancellationToken ct)
    {
        var area = (await towns.GetAsync(EntranceNpc.TownId, ct).ConfigureAwait(false))?.AreaAt(EntranceNpc.AreaId);
        if (area is null) return false;
        var map = area.MapPath.Replace('\\', '/');
        var nameStart = map.LastIndexOf('/') + 1;
        foreach (var candidate in new[] { map, map.Insert(nameStart, "(r)"), map.Insert(nameStart, "(f)") })
            if ((await towns.GetNpcIdsAsync(candidate, ct).ConfigureAwait(false)).Contains(EntranceNpcId))
                return false;
        return await towns.GetMapGeometryAsync(map, ct).ConfigureAwait(false) is { NpcPositions: not null };
    }

    internal sealed record Settings(IReadOnlyList<HotDealOffer> Offers, bool NativePanelEnabled);
}

internal sealed record HotDealOffer(DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Name,
    int ItemId, int Quantity, int Hearts, int Gold, int Stock)
{
    internal bool IsOnSaleAt(DateTimeOffset now) => StartsAt <= now && now < EndsAt;

    internal bool IsValidAfter(HotDealOffer? previous) =>
        StartsAt > DateTimeOffset.UnixEpoch && EndsAt > StartsAt
        && StartsAt.Ticks % TimeSpan.TicksPerSecond == 0 && EndsAt.Ticks % TimeSpan.TicksPerSecond == 0
        && ItemId > 0 && Quantity > 0 && Hearts > 0 && Stock > 0 && Gold > 0
        && !string.IsNullOrWhiteSpace(Name) && Name.Length <= 40 && !Name.Any(char.IsControl)
        && (previous is null || previous.EndsAt <= StartsAt);
}

internal sealed record HotDealSale(string ActivationId, long Slot, string Code, DateTimeOffset EndsAt, string Name,
    ItemDeliveryGrant Reward, int HeartItemId, int Hearts, int Gold, int Stock);
