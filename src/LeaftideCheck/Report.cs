using System.Text;

namespace LeaftideCheck;

internal sealed class Report
{
    public string ToolVersion { get; set; } = "";
    public DateTime Utc { get; set; }
    public string GameServer { get; set; } = "";
    public bool NameResolved { get; set; }
    public List<PortResult> Ports { get; set; } = new();
    public List<Adapter> Adapters { get; set; } = new();
    public List<GameProcess> Games { get; set; } = new();
    public List<string> Results { get; set; } = new();

    /// <summary>
    /// Plain statements of what was seen, with advice only where the evidence is clear, and only on the player's side.
    /// </summary>
    public static List<string> Conclusions(Report r)
    {
        var lines = new List<string>();
        if (!r.NameResolved)
        {
            lines.Add("The server's name could not be looked up. Check that other websites work; restarting your router often fixes this.");
            return lines;
        }

        var tested = r.Ports.Where(p => p.Sent > 0).ToList();
        var silent = tested.Where(p => p.Answered == 0).ToList();
        var good = tested.Where(p => p.Answered > 0).ToList();

        if (tested.Count == 0)
            lines.Add("The network test could not run.");
        else if (good.Count == 0)
            lines.Add("No answer from the server on any port. The server may be down, or something on your side (router, firewall, security program or VPN) is blocking it. Check with others whether the server is up first.");
        else if (silent.Count > 0)
            lines.Add($"The server's answers arrive on some ports but not on port {string.Join(", ", silent.Select(p => p.LocalPort))}. A router holding on to an old connection does this: unplug your modem and router for 30 seconds.");
        else
        {
            var sent = good.Sum(p => p.Sent);
            var lost = sent - good.Sum(p => p.Answered);
            lines.Add(lost * 100 >= sent * 10
                ? $"The server's answers reach this computer, but {lost} of {sent} were lost. On Wi-Fi, try a cable; pause downloads and streams."
                : "The server's answers reach this computer.");
        }

        foreach (var p in r.Ports.Where(p => p.Sent == 0 && p.FromHistory && p.Error != null))
            lines.Add($"Port {p.LocalPort}, where logins failed before, could not be tested: {p.Error}.");

        var frozen = r.Games.Count(g => !g.Responding);
        if (frozen > 0)
            lines.Add($"{frozen} game window{(frozen == 1 ? " is" : "s are")} not responding.");
        if (r.Adapters.Any(a => a.LooksLikeVpn))
            lines.Add("A VPN looks active. If you have connection trouble, try once with it turned off.");
        return lines;
    }

    /// <summary>The whole report as the player sees it. What is shown here is exactly what is sent.</summary>
    public string ToText()
    {
        var s = new StringBuilder();
        s.Append($"Leaftide Connection Check {ToolVersion}, {Utc:yyyy-MM-dd HH:mm} UTC\n");
        s.Append($"Game server: {GameServer} ({(NameResolved ? "name found" : "name NOT found")})\n\n");
        s.Append("Network test\n");
        foreach (var p in Ports)
        {
            s.Append($"  Port {p.LocalPort}{(p.FromHistory ? " (logins failed here before)" : "")}: ");
            s.Append(p.Sent == 0 ? $"not tested, {p.Error}" : $"{p.Answered} of {p.Sent} answered{(p.MedianMs is { } ms ? $", about {ms} ms" : "")}{(p.Error != null ? $", error {p.Error}" : "")}");
            s.Append('\n');
        }
        s.Append("\nNetwork connections in use\n");
        foreach (var a in Adapters)
            s.Append($"  {a.Kind}: {a.Description}\n");
        s.Append($"\nGame windows open: {Games.Count}\n");
        foreach (var g in Games)
            s.Append($"  {(g.Responding ? "responding" : "NOT responding")}{(g.Running is { } t ? $", open {(int)t.TotalMinutes} minutes" : "")}\n");
        s.Append("\nWhat this shows\n");
        foreach (var line in Results)
            s.Append($"  - {line}\n");
        return s.ToString();
    }
}
