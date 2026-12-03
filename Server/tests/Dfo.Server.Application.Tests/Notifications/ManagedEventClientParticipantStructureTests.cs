using System.Reflection;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Application.Tests.Sessions.Entry;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Protocol;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Notifications;

[Trait("Category", "Unit")]
public sealed class ManagedEventClientParticipantStructureTests
{
    [Fact]
    public void Production_participants_use_only_domain_services_and_hold_no_entry_boundary()
    {
        var production = ParticipantsIn(typeof(ProtocolModule).Assembly).ToArray();
        var services = new ServiceCollection();
        new ProtocolModule().ConfigureServices(services, new ConfigurationBuilder().Build());
        var registered = services.Select(descriptor => descriptor.ImplementationInstance)
            .OfType<ManagedEventClientRegistration>().Select(registration => registration.ParticipantType);

        Assert.NotEmpty(production);
        Assert.Equal(production.OrderBy(type => type.FullName), registered.OrderBy(type => type.FullName));
        var violations = production.SelectMany(Violations).ToArray();
        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void The_guard_refuses_non_domain_dependencies_and_a_fence_inherited_through_a_field()
    {
        var found = ParticipantsIn(typeof(ManagedEventClientParticipantStructureTests).Assembly);
        Assert.Contains(typeof(Compliant), found);
        Assert.Contains(typeof(TakesOutbox), found);
        Assert.Contains(typeof(InheritsFence), found);
        Assert.Empty(Violations(typeof(Compliant)));
        var outbox = Violations(typeof(TakesOutbox));
        Assert.Contains(outbox, message => message.Contains("reaches IGameCommandOutbox", StringComparison.Ordinal));
        Assert.Contains(outbox, message => message.Contains("is not an Abstractions domain service", StringComparison.Ordinal));
        Assert.Contains(Violations(typeof(InheritsFence)),
            message => message.Contains("reaches IParticipantTransactionFence", StringComparison.Ordinal));
    }

    private static IEnumerable<Type> ParticipantsIn(Assembly assembly) =>
        assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false }
            && typeof(IManagedEventClientParticipant).IsAssignableFrom(type));

    private static IEnumerable<string> Violations(Type type)
    {
        foreach (var violation in SessionEntryStructureTests.Violations(type))
            yield return violation;
        for (var owner = type; owner is not null && owner != typeof(object); owner = owner.BaseType)
        {
            foreach (var constructor in owner.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            foreach (var parameter in constructor.GetParameters())
                if (!NotificationHandlerArchitectureTests.IsDomainService(parameter.ParameterType))
                    yield return $"{owner.Name}({parameter.ParameterType.Name} {parameter.Name}) is not an Abstractions domain service.";
        }
    }

    private abstract class Sample : IManagedEventClientParticipant
    {
        public ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
            CancellationToken cancellationToken) => ValueTask.FromResult<IReadOnlyList<ManagedEventClientContribution>>([]);
    }

    private sealed class Compliant(ICharacterDomainService characters) : Sample
    {
        public override string ToString() => characters.ToString()!;
    }

    private sealed class TakesOutbox(IGameCommandOutbox outbox) : Sample
    {
        public override string ToString() => outbox.ToString()!;
    }

    private abstract class FenceHolder : Sample
    {
        private readonly Lazy<IParticipantTransactionFence>? fence = null;

        public override string ToString() => fence?.ToString() ?? string.Empty;
    }

    private sealed class InheritsFence : FenceHolder;
}
