using System.Net;
using System.Net.Sockets;
using System.Reflection;
using LeaftideCheck;

var built = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
    .ToDictionary(a => a.Key, a => a.Value ?? "");
string Option(string name, string fallback)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
}

var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "?";
var exe = Environment.ProcessPath;
var token = Portal.TokenFromFileName(exe);
var portalText = Option("--portal", built.GetValueOrDefault("PortalUrl", ""));
// the command line may only point the portal at this same computer (development): a shortcut can't redirect reports
if (Array.IndexOf(args, "--portal") >= 0 && Portal.ValidPortal(portalText) is not { IsLoopback: true })
    portalText = built.GetValueOrDefault("PortalUrl", "");
var portal = Portal.ValidPortal(portalText);

Console.WriteLine($"Leaftide Connection Check {version}");
Console.WriteLine("Checks your connection to the game server. It changes nothing, and sends nothing without asking.\n");

var plan = token != null && portal != null ? await Portal.GetPlanAsync(portal, token) : null;
if (token != null && portal != null && plan == null)
    Console.WriteLine("Your one-time link has expired or the web portal can't be reached. Checks still run; the report can't be sent.\n");

var host = Option("--server", plan?.GameHost is { Length: > 0 } h ? h : built.GetValueOrDefault("GameHost", ""));
var port = int.TryParse(Option("--port", ""), out var p) ? p
    : plan is { GamePort: > 0 and < 65536 } ? plan.GamePort
    : int.TryParse(built.GetValueOrDefault("GamePort", ""), out var bp) ? bp : 9000;
if (host.Length == 0)
{
    Console.WriteLine("No game server is set for this build. Download the program from your Connection History page,");
    Console.WriteLine("or run it with: --server <name or address>");
    return Finish(1);
}

var report = new Report { ToolVersion = version, Utc = DateTime.UtcNow, GameServer = $"{host}:{port}" };

Console.WriteLine("Testing the network (about half a minute)...");
IPAddress? address = null;
try
{
    var found = await Dns.GetHostAddressesAsync(host);
    address = found.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? found.FirstOrDefault();
}
catch (Exception ex) when (ex is SocketException or ArgumentException) { }
report.NameResolved = address != null;

if (address != null)
{
    var server = new IPEndPoint(address, port);
    var history = (plan?.HistoryPorts ?? new()).Where(x => x is > 1023 and < 65536).Distinct().Take(Portal.MaxHistoryPorts);
    foreach (var local in history)
        report.Ports.Add(await Probe.RunAsync(server, local, true));
    for (var i = 0; i < 2; i++)
        report.Ports.Add(await Probe.RunAsync(server, 0, false));
}
report.Adapters = Machine.ActiveAdapters();
report.Games = Machine.GameProcesses();

var frozen = report.Games.Where(g => !g.Responding).ToList();
if (frozen.Count > 0 && Ask($"\n{frozen.Count} game window(s) are not responding. Close them now?"))
{
    var closed = frozen.Count(g => Machine.CloseFrozenGame(g.Id));
    Console.WriteLine($"Closed {closed}.");
    report.Games = Machine.GameProcesses();
}

report.Results = Report.Conclusions(report);
var text = report.ToText();
Console.WriteLine("\n" + text);

if (plan != null && Ask("Send this report to your Connection History page? Only what you see above is sent."))
    Console.WriteLine(await Portal.SendAsync(portal!, token!, text)
        ? "Sent. You can close this window."
        : "Could not send it. You can copy the text above to staff instead.");
else
    Console.WriteLine("Nothing was sent.");

return Finish(0);

bool Ask(string question)
{
    if (Console.IsInputRedirected)
        return false;
    Console.Write($"{question} [y/N] ");
    return Console.ReadLine()?.Trim().StartsWith("y", StringComparison.OrdinalIgnoreCase) == true;
}

int Finish(int code)
{
    var downloaded = token != null && exe != null && !args.Contains("--keep");
    if (!Console.IsInputRedirected)
    {
        Console.WriteLine(downloaded ? "\nPress Enter to close. This program then deletes its own file." : "\nPress Enter to close.");
        Console.ReadLine();
    }
    if (downloaded)
        SelfDelete.Schedule(exe!);
    return code;
}
