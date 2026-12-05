using System.Diagnostics;
using System.Net.NetworkInformation;

namespace LeaftideCheck;

internal sealed record Adapter(string Kind, bool LooksLikeVpn, string Description);

internal sealed record GameProcess(int Id, bool Responding, TimeSpan? Running);

internal static class Machine
{
    private static readonly string[] VpnWords =
        { "vpn", "wireguard", "wintun", "tap-windows", "tap-nordvpn", "openvpn", "nordlynx", "tailscale", "zerotier", "hamachi", "warp" };

    public static bool LooksLikeVpn(NetworkInterfaceType type, string name, string description)
    {
        if (type == NetworkInterfaceType.Ppp)
            return true;
        var text = (name + " " + description).ToLowerInvariant();
        return VpnWords.Any(text.Contains);
    }

    /// <summary>Adapters that are up and have a gateway or look like a VPN. No addresses, network names or MACs.</summary>
    public static List<Adapter> ActiveAdapters()
    {
        var list = new List<Adapter>();
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                continue;
            var vpn = LooksLikeVpn(n.NetworkInterfaceType, n.Name, n.Description);
            if (!vpn && n.GetIPProperties().GatewayAddresses.Count == 0)
                continue;
            var kind = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi"
                : n.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? "wired"
                : "other";
            list.Add(new Adapter(vpn ? "VPN" : kind, vpn, n.Description));
        }
        return list;
    }

    /// <summary>Running game windows. Window titles are not read: they can hold character names.</summary>
    public static List<GameProcess> GameProcesses()
    {
        var list = new List<GameProcess>();
        foreach (var p in Process.GetProcessesByName("acclient"))
        {
            using (p)
            {
                try
                {
                    TimeSpan? running = null;
                    try { running = DateTime.Now - p.StartTime; }
                    catch (System.ComponentModel.Win32Exception) { /* started by another user: age unknown */ }
                    list.Add(new GameProcess(p.Id, p.Responding, running));
                }
                catch (InvalidOperationException) { /* closed while we looked */ }
            }
        }
        return list;
    }

    /// <summary>Closes one frozen game window, after the player said yes. Only ever a process named acclient.</summary>
    public static bool CloseFrozenGame(int id)
    {
        try
        {
            using var p = Process.GetProcessById(id);
            if (!p.ProcessName.Equals("acclient", StringComparison.OrdinalIgnoreCase))
                return false;
            p.Refresh();
            if (p.Responding)
                return false;   // it came back: leave it alone
            p.Kill();
            return p.WaitForExit(5000);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
