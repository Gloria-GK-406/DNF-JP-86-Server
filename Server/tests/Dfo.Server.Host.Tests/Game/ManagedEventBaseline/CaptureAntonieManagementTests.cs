using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class CaptureAntonieManagementTests
{
    [Fact]
    public async Task Gold_egg_jar_is_removed_and_placed_once_as_the_event_changes()
    {
        await using var host = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton<ITownDefinitionSource, SeriaTownContent>();
        });
        await host.SeedPlayerAsync();
        await host.SelectCharacterAsync();
        host.StandInDarkCitySeriaRoom();

        await Change(new(10500, 0, "configure", "抓住安图妮", "抓住安图妮", "", "", "",
            host.Now.AddHours(-1), host.Now.AddHours(1)));
        Assert.Equal(new byte[] { 2 }, Modes());

        await Change(new(10500, 1, "enable"));
        Assert.Equal(new byte[] { 2, 1 }, Modes());

        await Change(new(10500, 2, "disable"));
        Assert.Equal(new byte[] { 2 }, Modes());

        await Change(new(10500, 3, "enable"));
        Assert.Equal(new byte[] { 2, 1 }, Modes());

        byte[] Modes() => host.SelectedFrames.Where(frame => frame[0] == 0
                && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x027F
                && Encoding.ASCII.GetString(frame.AsSpan(20)).Contains("[npc]3018 ", StringComparison.Ordinal))
            .Select(frame =>
            {
                Assert.Equal(frame.Length - 20, BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(16)));
                Assert.Equal("[map]2 0[/map][npc]3018 `left` 650 225 0[/npc]", Encoding.ASCII.GetString(frame.AsSpan(20)));
                return frame[15];
            }).ToArray();

        async Task Change(EventChange change)
        {
            using var response = await host.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await host.DrainConfigurationRefreshAsync());
        }
    }

    private sealed class SeriaTownContent : ITownDefinitionSource
    {
        private static readonly TownDefinition DarkCity = new(2, "Underfoot", [new(0, "Gate", TownAreaKind.Gate, 474, 234)]);

        public ValueTask<IReadOnlyList<TownDefinition>> GetAllAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<TownDefinition>>([DarkCity]);

        public ValueTask<TownDefinition?> GetAsync(int townId, CancellationToken cancellationToken) =>
            ValueTask.FromResult<TownDefinition?>(townId == DarkCity.TownId ? DarkCity : null);

        public ValueTask<MapGeometry?> GetMapGeometryAsync(string mapPath, CancellationToken cancellationToken) =>
            ValueTask.FromResult<MapGeometry?>(null);
    }
}
