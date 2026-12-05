using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LeaftideCheck.Tests;

[TestClass]
public class Tests
{
    [TestMethod]
    public void TrackerPing_IsAWellFormedLoginRequest()
    {
        var p = GameProtocol.BuildTrackerPing(123);

        Assert.AreEqual(GameProtocol.FlagLoginRequest, BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(4)));
        Assert.AreEqual(p.Length - 20, BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(16)));
        Assert.AreEqual(0, (p.Length - 20) % 4);
        StringAssert.Contains(Encoding.ASCII.GetString(p), "acservertracker:");

        var header = p.AsSpan(0, 20).ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(8), 0xBADD70DD);
        Assert.AreEqual(GameProtocol.Hash32(header) + GameProtocol.Hash32(p.AsSpan(20)), BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(8)));
    }

    [TestMethod]
    public async Task Probe_CountsOnlyConnectRequests()
    {
        using var fake = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var server = (IPEndPoint)fake.Client.LocalEndPoint!;
        var answering = Task.Run(async () =>
        {
            for (var i = 0; i < 2; i++)
            {
                var got = await fake.ReceiveAsync();
                var reply = new byte[20];
                BinaryPrimitives.WriteUInt32LittleEndian(reply.AsSpan(4), GameProtocol.FlagConnectRequest);
                await fake.SendAsync(new byte[20], got.RemoteEndPoint);   // not an answer
                await fake.SendAsync(reply, got.RemoteEndPoint);
            }
        });

        var r = await Probe.RunAsync(server, 0, false, pings: 2);
        await answering;

        Assert.AreEqual(2, r.Sent);
        Assert.AreEqual(2, r.Answered);
    }

    [TestMethod]
    public async Task Probe_APortInUseIsReported_NotStolen()
    {
        using var holder = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
        var held = ((IPEndPoint)holder.Client.LocalEndPoint!).Port;

        var r = await Probe.RunAsync(new IPEndPoint(IPAddress.Loopback, 9), held, true, pings: 1);

        Assert.AreEqual(0, r.Sent);
        Assert.IsNotNull(r.Error);
    }

    [TestMethod]
    [DataRow(@"C:\d\LeaftideCheck-abcdefghij0123456789.exe", "abcdefghij0123456789")]
    [DataRow(@"C:\d\LeaftideCheck-abcdefghij0123456789 (1).exe", "abcdefghij0123456789")]
    [DataRow(@"C:\d\LeaftideCheck.exe", null)]
    [DataRow(@"C:\d\LeaftideCheck-short.exe", null)]
    [DataRow(@"C:\d\Other-abcdefghij0123456789.exe", null)]
    public void Token_ComesFromTheFileName(string path, string? token) => Assert.AreEqual(token, Portal.TokenFromFileName(path));

    [TestMethod]
    public void Portal_MustBeHttps_OrThisComputer()
    {
        Assert.IsNotNull(Portal.ValidPortal("https://example.test/"));
        Assert.IsNotNull(Portal.ValidPortal("http://localhost:5001/"));
        Assert.IsNull(Portal.ValidPortal("http://example.test/"));
        Assert.IsNull(Portal.ValidPortal("file:///c:/x"));
        Assert.IsNull(Portal.ValidPortal(""));
    }

    [TestMethod]
    public void Vpn_IsRecognised()
    {
        Assert.IsTrue(Machine.LooksLikeVpn(NetworkInterfaceType.Ethernet, "Local Area Connection", "TAP-Windows Adapter V9"));
        Assert.IsTrue(Machine.LooksLikeVpn(NetworkInterfaceType.Ppp, "x", "y"));
        Assert.IsFalse(Machine.LooksLikeVpn(NetworkInterfaceType.Ethernet, "Ethernet", "Realtek PCIe GbE Family Controller"));
    }

    private static Report With(params PortResult[] ports) => new() { NameResolved = true, Ports = ports.ToList() };

    [TestMethod]
    public void OneSilentPort_AmongWorkingOnes_SuggestsTheRouter()
    {
        var text = string.Join(" ", Report.Conclusions(With(new PortResult(10551, true, 10, 0, null, null), new PortResult(5000, false, 10, 10, 20, null))));
        StringAssert.Contains(text, "not on port 10551");
        StringAssert.Contains(text, "router");
    }

    [TestMethod]
    public void NothingAnswering_DoesNotBlameEitherSide()
    {
        var text = string.Join(" ", Report.Conclusions(With(new PortResult(5000, false, 10, 0, null, null))));
        StringAssert.Contains(text, "server may be down");
    }

    [TestMethod]
    public void AllAnswering_SaysOnlyThat()
    {
        var lines = Report.Conclusions(With(new PortResult(5000, false, 10, 10, 20, null)));
        Assert.AreEqual(1, lines.Count);
        Assert.AreEqual("The server's answers reach this computer.", lines[0]);
    }
}
