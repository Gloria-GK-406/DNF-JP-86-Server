using System.Threading.Channels;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Sessions.Lifecycle;

/// <summary>The executor owns identities and capacity. The producer can only wait for the presence of a batch.</summary>
internal sealed class GhostSessionMailbox
{
    private readonly HashSet<SelectedSessionIdentity> pending = [];
    private readonly Channel<bool> signal = System.Threading.Channels.Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        SingleReader = false,
        SingleWriter = true,
        FullMode = BoundedChannelFullMode.DropWrite,
    });

    public void Reserve(int candidates)
    {
        GameplayWriteAssertion.Writing(nameof(GhostSessionMailbox) + "." + nameof(Reserve));
        pending.EnsureCapacity(checked(pending.Count + candidates));
    }

    public void Add(SelectedSessionIdentity session)
    {
        GameplayWriteAssertion.Writing(nameof(GhostSessionMailbox) + "." + nameof(Add));
        pending.Add(session);
    }

    /// <summary>Called after completion, where waking the producer may take the channel's lock.</summary>
    public void Wake()
    {
        GameplayWriteAssertion.Writing(nameof(GhostSessionMailbox) + "." + nameof(Wake));
        if (pending.Count != 0)
            signal.Writer.TryWrite(true);
    }

    public ValueTask<bool> WaitAsync(CancellationToken cancellationToken) => signal.Reader.WaitToReadAsync(cancellationToken);

    public SelectedSessionIdentity[] Take()
    {
        GameplayWriteAssertion.Writing(nameof(GhostSessionMailbox) + "." + nameof(Take));
        var batch = pending.ToArray();
        pending.Clear();
        signal.Reader.TryRead(out _);
        return batch;
    }
}
