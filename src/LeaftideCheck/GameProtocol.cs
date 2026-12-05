using System.Buffers.Binary;
using System.Text;

namespace LeaftideCheck;

/// <summary>
/// The one game packet this tool sends: the "server list ping" that server trackers use. The server answers it without
/// creating a session or touching any account, so it is a safe way to see whether the server's answers reach this PC.
/// Packet layout and checksum follow the open-source ACEmulator server.
/// </summary>
internal static class GameProtocol
{
    public const int HeaderSize = 20;
    public const uint FlagLoginRequest = 0x00010000;
    public const uint FlagConnectRequest = 0x00040000;
    private const uint ChecksumPlaceholder = 0xBADD70DD;
    private const uint NetAuthAccountOnly = 1;
    // ACEmulator's public tracker ping account name: not a real account, no password.
    private const string TrackerAccount = "acservertracker:jj9h26hcsggc";
    private const string ClientVersion = "1802";

    public static uint Hash32(ReadOnlySpan<byte> data)
    {
        var sum = (uint)data.Length << 16;
        var i = 0;
        for (; i + 4 <= data.Length; i += 4)
            sum += BinaryPrimitives.ReadUInt32LittleEndian(data[i..]);
        var shift = 3;
        for (; i < data.Length; i++)
            sum += (uint)data[i] << (8 * shift--);
        return sum;
    }

    public static byte[] BuildTrackerPing(uint timestamp)
    {
        var tail = new MemoryStream();
        var w = new BinaryWriter(tail);
        w.Write(NetAuthAccountOnly);
        w.Write(0u);               // auth flags
        w.Write(timestamp);
        WriteString16L(w, TrackerAccount);
        WriteString16L(w, "");     // account to log in as

        var body = new MemoryStream();
        var b = new BinaryWriter(body);
        WriteString16L(b, ClientVersion);
        b.Write((uint)tail.Length);
        b.Write(tail.ToArray());

        var payload = body.ToArray();
        var packet = new byte[HeaderSize + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(4), FlagLoginRequest);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(8), ChecksumPlaceholder);
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(16), (ushort)payload.Length);
        payload.CopyTo(packet, HeaderSize);

        var checksum = Hash32(packet.AsSpan(0, HeaderSize)) + Hash32(payload);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(8), checksum);
        return packet;
    }

    /// <summary>True for the server's answer to the ping (a ConnectRequest packet).</summary>
    public static bool IsConnectRequest(ReadOnlySpan<byte> packet) =>
        packet.Length >= HeaderSize && (BinaryPrimitives.ReadUInt32LittleEndian(packet[4..]) & FlagConnectRequest) != 0;

    private static void WriteString16L(BinaryWriter w, string s)
    {
        var bytes = Encoding.ASCII.GetBytes(s);
        w.Write((ushort)bytes.Length);
        w.Write(bytes);
        var pad = (4 - (2 + bytes.Length) % 4) % 4;
        for (var i = 0; i < pad; i++)
            w.Write((byte)0);
    }
}
