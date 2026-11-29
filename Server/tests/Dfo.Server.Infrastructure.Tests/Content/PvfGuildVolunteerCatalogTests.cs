using Dfo.Server.Data.Guilds;
using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Infrastructure.Tests.Content;

public sealed class PvfGuildVolunteerCatalogTests
{
    [SkippableFact]
    public void Reads_native_guild_volunteer_terms_and_restrictions()
    {
        var options = new PvfContentOptions();
        Skip.If(options.ResolveArchivePath() is null, "Script.pvf unavailable; set PVF_ARCHIVE_PATH.");
        using var provider = new PvfArchiveProvider(options);
        var catalog = Assert.IsType<GuildContentCatalog>(new PvfGuildEconomySource(provider).ReadContentCatalog());
        Assert.Collection(catalog.Products.Values.Where(product => product.Kind == GuildContentKind.Volunteer).OrderBy(product => product.ProductId),
            product => Assert.Equal((4u, 1, 1000, 0, false), (product.ProductId, product.DurationDays, product.Price, product.Value, product.CanGift)),
            product => Assert.Equal((7u, 7, 7000, 0, false), (product.ProductId, product.DurationDays, product.Price, product.Value, product.CanGift)),
            product => Assert.Equal((10u, 30, 30000, 0, false), (product.ProductId, product.DurationDays, product.Price, product.Value, product.CanGift)));
        var rules = Assert.IsType<GuildVolunteerRules>(catalog.Volunteers);
        Assert.Equal((100, 25, TimeSpan.FromSeconds(20)), ((int)rules.RegistrationRents, (int)rules.RentalUses, rules.Cooldown));
        Assert.Equal(50, rules.Prices.Count);
        Assert.Equal(new(25000, 0), rules.Prices[80]);
        Assert.Contains(200, rules.ForbiddenDungeons);
        Assert.Contains(17073, rules.ForbiddenMaps);
    }
}
