using System;
using ChainSweep.Core.Commands;
using ChainSweep.Core.Replay;
using ChainSweep.Core.Tests.Endless;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Replay;

/// <summary>ARCHITECTURE §14 (M8): the compressed replay round-trips bit for bit and rejects broken data.</summary>
public sealed class ReplayCodecTests
{
    private const int MaxCommands = 1 << 20, MaxBytes = 1 << 26;

    [Fact]
    public void RoundTrip_EveryKindAndExtremeValues()
    {
        var kinds = (CommandKind[])Enum.GetValues(typeof(CommandKind));
        var rnd = new Random(1);
        var list = new Command[5000];
        double t = 0;
        for (int i = 0; i < list.Length; i++)
        {
            t += rnd.NextDouble() * 50;
            int cell = (i % 97) switch { 0 => int.MinValue, 1 => int.MaxValue, 2 => -1, _ => rnd.Next(-100000, 1 << 30) };
            double ms = (i % 89) switch { 0 => double.NaN, 1 => -0.0, 2 => double.MaxValue, 3 => double.Epsilon, _ => t };
            list[i] = new Command(kinds[i % kinds.Length], cell, ms, (i % 13) - 3);
        }
        var back = ReplayCodec.Decode(ReplayCodec.Encode(list), MaxCommands, MaxBytes);
        Assert.Equal(list.Length, back.Length);
        for (int i = 0; i < list.Length; i++)
        {
            Assert.Equal(list[i].Kind, back[i].Kind);
            Assert.Equal(list[i].Cell, back[i].Cell);
            Assert.Equal(list[i].Slot, back[i].Slot);
            Assert.Equal(BitConverter.DoubleToInt64Bits(list[i].Ms), BitConverter.DoubleToInt64Bits(back[i].Ms));
        }
        Assert.Empty(ReplayCodec.Decode(ReplayCodec.Encode(ReadOnlySpan<Command>.Empty), MaxCommands, MaxBytes));
    }

    [Fact]
    public void RealFieldLog_RoundTrips_AndCompresses()
    {
        var s = FieldBot.Start(7);
        FieldBot.SweepEast(s, 0, 40);
        var log = s.CommandLog.ToArray();
        string text = ReplayCodec.ToText(log);
        Assert.Equal(log, ReplayCodec.FromText(text, MaxCommands, MaxBytes));
        int rawSize = log.Length * 20; // Kind + Cell + Ms + Slot as plain fields
        Assert.True(ReplayCodec.Encode(log).Length * 4 < rawSize, $"{ReplayCodec.Encode(log).Length} bytes for {log.Length} commands");
    }

    [Fact]
    public void Broken_Data_IsAFormatException()
    {
        var good = ReplayCodec.Encode(new[] { Command.Dig(5, 1), Command.Tick(16), Command.Flag(7, 20) });
        Assert.Throws<FormatException>(() => ReplayCodec.FromText("not base64!!", MaxCommands, MaxBytes));
        Assert.Throws<FormatException>(() => ReplayCodec.Decode(new byte[] { 1, 2, 3, 4, 5 }, MaxCommands, MaxBytes));
        Assert.Throws<FormatException>(() => ReplayCodec.Decode(good.AsSpan(0, good.Length / 2).ToArray(), MaxCommands, MaxBytes));
        Assert.Throws<FormatException>(() => ReplayCodec.Decode(good, 2, MaxBytes)); // too many commands
        Assert.Throws<FormatException>(() => ReplayCodec.Decode(ReplayCodec.Encode(new Command[2000]), MaxCommands, 1024)); // too large
        Assert.Throws<FormatException>(() => ReplayCodec.Decode(null!, MaxCommands, MaxBytes));
        // Valid DEFLATE of something that isn't a replay.
        var other = ReplayCodec.Encode(Array.Empty<Command>());
        var raw = Inflate(other);
        raw[0] = (byte)'X';
        Assert.Throws<FormatException>(() => ReplayCodec.Decode(Deflate(raw), MaxCommands, MaxBytes));
        raw[0] = (byte)'C';
        raw[4] = 99; // unknown format version
        Assert.Throws<FormatException>(() => ReplayCodec.Decode(Deflate(raw), MaxCommands, MaxBytes));
    }

    private static byte[] Inflate(byte[] data)
    {
        using var z = new System.IO.Compression.DeflateStream(new System.IO.MemoryStream(data), System.IO.Compression.CompressionMode.Decompress);
        var o = new System.IO.MemoryStream();
        z.CopyTo(o);
        return o.ToArray();
    }

    private static byte[] Deflate(byte[] raw)
    {
        var o = new System.IO.MemoryStream();
        using (var z = new System.IO.Compression.DeflateStream(o, System.IO.Compression.CompressionLevel.Fastest, true)) z.Write(raw);
        return o.ToArray();
    }

    [Fact]
    public void CoreBuildId_IsStable_AndNamesTheVersion()
    {
        Assert.StartsWith(CoreInfo.Version + "+", CoreInfo.BuildId);
        Assert.Equal(CoreInfo.BuildId, CoreInfo.BuildId);
        Assert.Equal(CoreInfo.Version.Length + 17, CoreInfo.BuildId.Length);
        _ = Tuning;
    }
}
