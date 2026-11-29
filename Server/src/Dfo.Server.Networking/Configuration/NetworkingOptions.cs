using System.Net;

namespace Dfo.Server.Networking.Configuration;

public sealed class NetworkingOptions
{
    public const string SectionName = "Networking";

    public bool Enabled { get; init; }

    public bool UdpDiscoveryEnabled { get; init; }

    public int ChannelPort { get; init; } = 7001;
    public IPAddress TcpBindAddress { get; init; } = IPAddress.Any;

    public IReadOnlyList<int> GamePorts { get; init; } = new[] { 10011 };
}
