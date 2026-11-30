using System;
using System.IO;
using System.IO.Compression;
using ChainSweep.Core.Commands;

namespace ChainSweep.Core.Replay;

/// <summary>
/// A board's command log as compact bytes (ARCHITECTURE §14: leaderboards get "the compressed replay"; M8 field saves
/// use it too). Format v1, then raw DEFLATE, then base64 for text:
/// <c>"CSRP"</c>, format byte, varint command count, then per command: kind byte, zigzag varint cell delta from the
/// previous command, zigzag varint slot, and the timestamp as the XOR of its IEEE bits with the previous one's
/// (trailing-zero count byte + varint of the rest), so it round-trips bit for bit.
/// </summary>
public static class ReplayCodec
{
    public const byte FormatVersion = 1;
    private static ReadOnlySpan<byte> Magic => "CSRP"u8;

    /// <summary>Commands → compressed bytes.</summary>
    public static byte[] Encode(ReadOnlySpan<Command> commands)
    {
        var raw = new MemoryStream(16 + commands.Length * 6);
        raw.Write(Magic);
        raw.WriteByte(FormatVersion);
        WriteVarint(raw, (ulong)commands.Length);
        int prevCell = 0;
        ulong prevBits = 0;
        foreach (var c in commands)
        {
            raw.WriteByte((byte)c.Kind);
            WriteVarint(raw, ZigZag((long)c.Cell - prevCell));
            WriteVarint(raw, ZigZag(c.Slot));
            ulong bits = unchecked((ulong)BitConverter.DoubleToInt64Bits(c.Ms));
            ulong x = bits ^ prevBits;
            int tz = x == 0 ? 64 : System.Numerics.BitOperations.TrailingZeroCount(x);
            raw.WriteByte((byte)tz);
            if (tz < 64) WriteVarint(raw, x >> tz);
            prevCell = c.Cell;
            prevBits = bits;
        }
        var packed = new MemoryStream();
        using (var z = new DeflateStream(packed, CompressionLevel.Optimal, leaveOpen: true))
            z.Write(raw.GetBuffer(), 0, (int)raw.Length);
        return packed.ToArray();
    }

    /// <exception cref="FormatException">Broken, truncated, unknown format, or over the limits.</exception>
    public static Command[] Decode(byte[] data, int maxCommands, int maxBytes)
    {
        if (data is null) throw new FormatException("No replay data.");
        byte[] raw;
        try
        {
            using var z = new DeflateStream(new MemoryStream(data), CompressionMode.Decompress);
            var o = new MemoryStream();
            var buf = new byte[8192];
            int n;
            while ((n = z.Read(buf, 0, buf.Length)) > 0)
            {
                if (o.Length + n > maxBytes) throw new FormatException("Replay is too large.");
                o.Write(buf, 0, n);
            }
            raw = o.ToArray();
        }
        catch (InvalidDataException e)
        {
            throw new FormatException("Replay is not valid DEFLATE data: " + e.Message, e);
        }
        int pos = 0;
        if (raw.Length < 5 || !raw.AsSpan(0, 4).SequenceEqual(Magic)) throw new FormatException("Not a replay.");
        pos = 4;
        if (raw[pos++] != FormatVersion) throw new FormatException("Unknown replay format " + raw[pos - 1] + ".");
        ulong count = ReadVarint(raw, ref pos);
        if (count > (ulong)maxCommands) throw new FormatException("Replay has too many commands.");
        if (count > (ulong)(raw.Length - pos) / 4) throw new FormatException("Replay is truncated."); // >= 4 bytes per command
        var list = new Command[(int)count];
        long prevCell = 0;
        ulong prevBits = 0;
        for (int i = 0; i < list.Length; i++)
        {
            if (pos >= raw.Length) throw new FormatException("Replay is truncated.");
            byte kind = raw[pos++];
            if (!Enum.IsDefined((CommandKind)kind)) throw new FormatException("Unknown command kind " + kind + ".");
            long cell = prevCell + UnZigZag(ReadVarint(raw, ref pos));
            long slot = UnZigZag(ReadVarint(raw, ref pos));
            if (cell < int.MinValue || cell > int.MaxValue || slot < int.MinValue || slot > int.MaxValue)
                throw new FormatException("Replay value out of range.");
            if (pos >= raw.Length) throw new FormatException("Replay is truncated.");
            int tz = raw[pos++];
            if (tz > 64) throw new FormatException("Replay timestamp is broken.");
            ulong bits = prevBits;
            if (tz < 64) bits ^= ReadVarint(raw, ref pos) << tz;
            list[i] = new Command((CommandKind)kind, (int)cell, BitConverter.Int64BitsToDouble(unchecked((long)bits)), (int)slot);
            prevCell = cell;
            prevBits = bits;
        }
        if (pos != raw.Length) throw new FormatException("Replay has trailing bytes.");
        return list;
    }

    public static string ToText(ReadOnlySpan<Command> commands) => Convert.ToBase64String(Encode(commands));

    /// <exception cref="FormatException"/>
    public static Command[] FromText(string text, int maxCommands, int maxBytes)
    {
        byte[] data;
        try { data = Convert.FromBase64String(text ?? ""); }
        catch (FormatException e) { throw new FormatException("Replay is not base64: " + e.Message, e); }
        return Decode(data, maxCommands, maxBytes);
    }

    private static ulong ZigZag(long v) => unchecked((ulong)((v << 1) ^ (v >> 63)));
    private static long UnZigZag(ulong v) => unchecked((long)(v >> 1) ^ -(long)(v & 1));

    private static void WriteVarint(Stream s, ulong v)
    {
        while (v >= 0x80)
        {
            s.WriteByte((byte)(v | 0x80));
            v >>= 7;
        }
        s.WriteByte((byte)v);
    }

    private static ulong ReadVarint(byte[] b, ref int pos)
    {
        ulong v = 0;
        for (int shift = 0; shift < 70; shift += 7)
        {
            if (pos >= b.Length) throw new FormatException("Replay is truncated.");
            byte x = b[pos++];
            v |= (ulong)(x & 0x7F) << shift;
            if ((x & 0x80) == 0) return v;
        }
        throw new FormatException("Replay varint is too long.");
    }
}
