using System.Runtime.CompilerServices;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Sessions.Lifecycle;

/// <summary>A role recipient's identity and its binding at the instant an outbound entry was registered.</summary>
internal readonly record struct SelectedSessionBinding(SelectedSessionIdentity Session, int Slot, long Generation)
{
    // Slot zero never binds, so this remains invalid at completion without consulting a directory.
    public static SelectedSessionBinding Missing(SelectedSessionIdentity session) => new(session, 0, -1);
}

/// <summary>The executor-owned world bindings. Registration resolves targets here, while completion reads the array.</summary>
internal sealed class SelectedSessionBindings
{
    private readonly Dictionary<NetworkConnectionContext, SelectedSessionBinding> active = new(ReferenceEqualityComparer.Instance);
    private readonly ConditionalWeakTable<SelectedSessionIdentity, HistoricalBinding> history = new();
    private sealed record HistoricalBinding(NetworkConnectionContext Connection, SelectedSessionBinding Binding);

    private readonly Stack<int> free = [];
    private long[] generations = new long[16];
    private int next = 1;

    public void Bind(NetworkConnectionContext connection, SelectedSessionIdentity session)
    {
        GameplayWriteAssertion.Writing(nameof(SelectedSessionBindings) + "." + nameof(Bind));
        if (active.ContainsKey(connection))
            throw new InvalidOperationException("The connection already has a world binding.");
        if (!free.TryPop(out var slot))
        {
            slot = next;
            if (slot == generations.Length)
                Array.Resize(ref generations, checked(generations.Length * 2));
            next++;
        }

        var binding = new SelectedSessionBinding(session, slot, generations[slot]);
        active.Add(connection, binding);
        history.AddOrUpdate(session, new(connection, binding));
    }

    public void Release(NetworkConnectionContext connection, SelectedSessionIdentity session)
    {
        GameplayWriteAssertion.Writing(nameof(SelectedSessionBindings) + "." + nameof(Release));
        if (!active.TryGetValue(connection, out var binding) || binding.Session != session)
            return;

        generations[binding.Slot] = checked(binding.Generation + 1);
        active.Remove(connection);
        free.Push(binding.Slot);
    }

    public SelectedSessionBinding? Freeze(NetworkConnectionContext connection, SelectedSessionIdentity? exact)
    {
        if (active.TryGetValue(connection, out var binding) && (exact is null || binding.Session == exact))
            return binding;
        if (exact is not null && history.TryGetValue(exact, out var retired)
            && ReferenceEquals(connection, retired.Connection))
            return retired.Binding;

        return exact is null ? null : SelectedSessionBinding.Missing(exact);
    }

    public bool IsCurrent(SelectedSessionBinding binding) => generations[binding.Slot] == binding.Generation;
}
