using System.Buffers.Binary;
using System.Text.Json;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.SeriaCommission;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class SeriaCommissionTests
{
    private const int WelcomeItem = 3033;
    private const int CompletionItem = 3034;
    private const ushort StateType = 0x0139;
    private const ushort WelcomeType = 0x0114;

    [PvfFact]
    public async Task Default_gifts_have_real_A21_mail_templates()
    {
        var archive = new PvfContentOptions().ResolveArchivePath()!;
        await using var host = await GmTestHost.StartAsync(realContent: true,
            configuration: new Dictionary<string, string?> { ["Pvf:ArchivePath"] = archive });
        var id = SeriaCommissionEvent.Definition.EventId;
        var csrf = await host.SignInAsync();
        var now = DateTimeOffset.UtcNow;
        using var configure = await host.PostAsync("/api/gm/v1/events", csrf, new EventChange(id, 0, "configure",
            "赛丽亚特殊委托", "委托", "", "", "", now.AddMinutes(-1), now.AddHours(1)));
        Assert.True(configure.IsSuccessStatusCode, await configure.Content.ReadAsStringAsync());
        using var enable = await host.PostAsync("/api/gm/v1/events", csrf, new EventChange(id, 1, "enable"));
        Assert.True(enable.IsSuccessStatusCode, await enable.Content.ReadAsStringAsync());
        var templates = host.Services.GetRequiredService<IItemDeliveryRuleService>();
        Assert.True((await templates.TemplateAsync(7833, default)).IsPile);
        Assert.True((await templates.TemplateAsync(7834, default)).IsPile);
    }

    [Fact]
    public async Task Selection_three_verified_settlements_and_repeated_checks_deliver_each_mail_once()
    {
        await using var server = await StartAsync();
        await server.SelectCharacterAsync();
        Assert.Empty(server.CommissionFrames());
        await server.ConfigureCommissionAsync(seconds: 86400);
        await server.ReselectCommissionCharacterAsync();

        var opening = server.CommissionFrames();
        Assert.Collection(opening,
            frame =>
            {
                Assert.Equal(WelcomeType, frame.Type);
                Assert.Equal(new byte[] { 0 }, frame.Body);
            },
            frame =>
            {
                Assert.Equal(StateType, frame.Type);
                Assert.Equal(86400u, BinaryPrimitives.ReadUInt32LittleEndian(frame.Body));
                Assert.Equal(0, frame.Body[4]);
            });
        await AssertItemsAsync(server, WelcomeItem);
        await server.CheckCommissionAsync(1, accepted: false);
        await server.CheckCommissionAsync(0, accepted: false);
        await AssertItemsAsync(server, WelcomeItem);

        await server.SendClearResultAsync(repeatReport: true);
        await server.ReselectCommissionCharacterAsync();
        var resumed = Assert.Single(server.CommissionFrames());
        Assert.Equal(StateType, resumed.Type);
        Assert.Equal(1, resumed.Body[4]);
        await AssertItemsAsync(server, WelcomeItem);

        await server.SendClearResultAsync();
        await AssertItemsAsync(server, WelcomeItem);
        await server.SendClearResultAsync();
        await AssertItemsAsync(server, WelcomeItem, CompletionItem);
        await server.CheckCommissionAsync(1, accepted: true);
        await server.CheckCommissionAsync(1, accepted: true);
        await server.ReselectCommissionCharacterAsync();
        Assert.Empty(server.CommissionFrames());
        await AssertItemsAsync(server, WelcomeItem, CompletionItem);
    }

    [Fact]
    public async Task First_eligible_selection_rolls_once_per_account_per_game_day_until_a_win()
    {
        var random = new CommissionRolls(5, 4);
        await using var server = await StartAsync(random);
        await server.ConfigureCommissionAsync(seconds: 86400, drawProbabilityPercent: 5);
        await server.SelectCharacterAsync();
        Assert.Empty(server.CommissionFrames());
        await AssertItemsAsync(server);

        await server.ReselectCommissionCharacterAsync();
        Assert.Empty(server.CommissionFrames());
        Assert.Equal(1, random.Calls);

        server.Now = server.Now.AddDays(1);
        await server.ReselectCommissionCharacterAsync();
        Assert.Equal(new[] { WelcomeType, StateType }, server.CommissionFrames().Select(frame => frame.Type));
        await AssertItemsAsync(server, WelcomeItem);

        await server.ReselectCommissionCharacterAsync();
        Assert.Equal(StateType, Assert.Single(server.CommissionFrames()).Type);
        Assert.Equal(2, random.Calls);
        await AssertItemsAsync(server, WelcomeItem);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Rejects_invalid_draw_percentages(int percent) =>
        Assert.Throws<ArgumentException>(() => SeriaCommissionEvent.Rules(SeriaCommissionEvent.Definition.InitialConfiguration with
        {
            Parameters = JsonSerializer.SerializeToElement(new
            {
                durationSeconds = 86400, minimumLevel = 1, welcomeItemId = 7833, completionItemId = 7834,
                drawProbabilityPercent = percent,
            }),
        }));

    [Fact]
    public void Old_parameters_use_the_default_draw_probability()
    {
        var configuration = SeriaCommissionEvent.Definition.InitialConfiguration with
        {
            Parameters = JsonSerializer.SerializeToElement(new
            {
                durationSeconds = 86400, minimumLevel = 1, welcomeItemId = 7833, completionItemId = 7834,
            }),
        };
        Assert.Equal(5, SeriaCommissionEvent.Rules(configuration).DrawProbabilityPercent);
    }

    [Fact]
    public async Task Practice_clear_and_expiry_do_not_pay_and_timeout_acknowledgement_survives_selection()
    {
        await using var server = await StartAsync();
        await server.ConfigureCommissionAsync(seconds: 15);
        await server.SelectCharacterAsync();
        await server.SendClearResultAsync(practice: true);
        await server.ReselectCommissionCharacterAsync();
        Assert.Equal(0, Assert.Single(server.CommissionFrames()).Body[4]);

        await server.SendClearResultAsync();
        await server.SendClearResultAsync();
        server.Now = server.Now.AddSeconds(15);
        await server.SendClearResultAsync();
        await server.ReselectCommissionCharacterAsync();
        var expired = Assert.Single(server.CommissionFrames());
        Assert.Equal(new byte[] { 1, 0, 0, 0, 2 }, expired.Body);

        await server.CheckCommissionAsync(1, accepted: false);
        await server.CheckCommissionAsync(0, accepted: true);
        await server.ReselectCommissionCharacterAsync();
        Assert.Empty(server.CommissionFrames());
        await AssertItemsAsync(server, WelcomeItem);
    }

    private static async Task AssertItemsAsync(ManagedEventBaselineHost server, params int[] expected)
    {
        var actual = await server.CommissionItemsAsync();
        Assert.Equal(expected, actual);
    }

    private static async Task<ManagedEventBaselineHost> StartAsync(ILotteryRandomSource? random = null)
    {
        var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSessionEntryParticipant<SeriaCommissionEntryParticipant>();
            GmMailTestContent.Register(services);
            if (random is not null)
                services.AddSingleton(random);
        });
        await server.SeedPlayerAsync();
        return server;
    }

    private sealed class CommissionRolls(params long[] values) : ILotteryRandomSource
    {
        public int Calls { get; private set; }

        public long NextInt64(long exclusiveUpperBound)
        {
            Assert.Equal(100L, exclusiveUpperBound);
            return values[Calls++];
        }
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    internal async Task ConfigureCommissionAsync(int seconds, int drawProbabilityPercent = 100)
    {
        var id = SeriaCommissionEvent.Definition.EventId;
        var parameters = JsonSerializer.SerializeToElement(new
        {
            durationSeconds = seconds,
            minimumLevel = 1,
            drawProbabilityPercent,
            welcomeItemId = 3033,
            completionItemId = 3034,
        });
        using var configure = await ChangeAsGmAsync(new EventChange(id, 0, "configure", "赛丽亚特殊委托",
            "委托", "", "", "", Now.AddMinutes(-1), Now.AddDays(2), parameters));
        Assert.True(configure.IsSuccessStatusCode, await configure.Content.ReadAsStringAsync());
        using var enable = await ChangeAsGmAsync(new(id, 1, "enable"));
        Assert.True(enable.IsSuccessStatusCode, await enable.Content.ReadAsStringAsync());
    }

    internal async Task ReselectCommissionCharacterAsync()
    {
        GmTestPlayers.Cleanup(host, Session);
        await SelectCharacterAsync();
    }

    internal (ushort Type, byte[] Body)[] CommissionFrames() => SelectedFrames
        .Where(frame => frame[0] == 0 && Opcode(frame) is 0x0114 or 0x0139)
        .Select(frame => (Opcode(frame), frame[15..])).ToArray();

    internal async Task<int[]> CommissionItemsAsync()
    {
        var mails = await Get<IMailboxQueryDomainService>().InboxAsync(new CharacterId(1));
        return mails.SelectMany(mail => mail.Attachments).Select(attachment =>
        {
            var item = Assert.IsType<MailAsset.Stackable>(attachment.Asset);
            Assert.Equal(1, item.Count);
            return item.ItemId;
        }).Order().ToArray();
    }

    internal async Task CheckCommissionAsync(byte reason, bool accepted)
    {
        outbound.Clear();
        var metadata = new GameMessageMetadata(1, 0x016C, 0, 1);
        var decoder = new SeriaCommissionCheckDecoder();
        Assert.Null(decoder.Decode(metadata, [2]));
        Assert.Null(decoder.Decode(metadata, [reason, 0]));
        var request = Assert.IsType<SeriaCommissionCheckRequest>(decoder.Decode(metadata, [reason]));
        Assert.Equal(accepted, await Get<ICommandBus>().SendAsync(new GameSeriaCommissionCommand(new(Connection), request)));
        var ack = Assert.Single(SelectedFrames, frame => frame[0] == 1 && Opcode(frame) == 0x016C);
        Assert.Equal(accepted ? new byte[] { 1 } : new byte[] { 0, 1 }, ack[15..]);
    }
}
