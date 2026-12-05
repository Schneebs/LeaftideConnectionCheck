using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace LeaftideCheck;

internal sealed record PortResult(int LocalPort, bool FromHistory, int Sent, int Answered, int? MedianMs, string? Error);

internal static class Probe
{
    public const int PingsPerPort = 10;
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Pings the game server from one local port (0: any free port). Read-only: the server answers and keeps nothing.
    /// </summary>
    public static async Task<PortResult> RunAsync(IPEndPoint server, int localPort, bool fromHistory, int pings = PingsPerPort)
    {
        UdpClient udp;
        try
        {
            udp = new UdpClient(new IPEndPoint(server.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, localPort));
        }
        catch (SocketException ex)
        {
            return new PortResult(localPort, fromHistory, 0, 0, null,
                ex.SocketErrorCode == SocketError.AddressAlreadyInUse
                    ? "in use by a program that is still running (often a game window)"
                    : ex.SocketErrorCode.ToString());
        }

        using (udp)
        {
            var usedPort = ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
            var times = new List<int>();
            var sent = 0;
            string? error = null;
            for (var i = 0; i < pings; i++)
            {
                try
                {
                    // answers to the previous ping that arrived late must not count for this one
                    while (udp.Available > 0)
                    {
                        var any = new IPEndPoint(server.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
                        udp.Receive(ref any);
                    }
                    var watch = Stopwatch.StartNew();
                    await udp.SendAsync(GameProtocol.BuildTrackerPing((uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds()), server);
                    sent++;
                    using var cancel = new CancellationTokenSource(Timeout);
                    while (true)
                    {
                        var reply = await udp.ReceiveAsync(cancel.Token);
                        if (reply.RemoteEndPoint.Address.Equals(server.Address) && GameProtocol.IsConnectRequest(reply.Buffer))
                        {
                            times.Add((int)watch.ElapsedMilliseconds);
                            break;
                        }
                    }
                }
                catch (OperationCanceledException) { /* no answer to this one */ }
                catch (SocketException ex)
                {
                    error = ex.SocketErrorCode.ToString();
                }
                await Task.Delay(150);
            }
            times.Sort();
            return new PortResult(usedPort, fromHistory, sent, times.Count, times.Count > 0 ? times[times.Count / 2] : null, error);
        }
    }
}
