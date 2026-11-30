using System;
using System.Globalization;

namespace ChainSweep.Core.Common;

/// <summary>
/// Non-negative score value that never overflows (GAMELOGIC §6.4, ARCHITECTURE §7).
/// Values below 2^53 are stored exactly as a <see cref="long"/>; larger values as a base-10
/// mantissa in [1, 10) plus an int exponent.
/// </summary>
public readonly struct BigScore : IEquatable<BigScore>, IComparable<BigScore>
{
    // 2^53: the largest range where every integer is exact in a double (implementation limit, not a rule).
    private const long ExactLimit = 9007199254740992L;

    private readonly long _small;
    private readonly double _mantissa;
    private readonly int _exponent;
    private readonly bool _isBig;

    private BigScore(long small)
    {
        _small = small;
        _mantissa = 0;
        _exponent = 0;
        _isBig = false;
    }

    private BigScore(double mantissa, int exponent)
    {
        _small = 0;
        _mantissa = mantissa;
        _exponent = exponent;
        _isBig = true;
    }

    public static BigScore Zero => default;

    public bool IsExact => !_isBig;

    public static BigScore FromLong(long value)
    {
        if (value < 0) throw new ArgumentOutOfRangeException(nameof(value), "BigScore is non-negative.");
        if (value < ExactLimit) return new BigScore(value);
        return FromMantExp(value, 0);
    }

    /// <summary>floor(value) for a non-negative finite double.</summary>
    public static BigScore FromFloor(double value)
    {
        if (double.IsNaN(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
        if (value < ExactLimit) return new BigScore((long)Math.Floor(value));
        if (double.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value));
        return FromMantExp(value, 0);
    }

    /// <summary>floor(chips × mult) without overflowing double range.</summary>
    public static BigScore MultiplyFloor(double chips, double mult)
    {
        if (chips < 0 || mult < 0 || double.IsNaN(chips) || double.IsNaN(mult))
            throw new ArgumentOutOfRangeException(nameof(chips));
        double p = chips * mult;
        if (p < ExactLimit) return new BigScore((long)Math.Floor(p));
        Split(chips, out double mc, out int ec);
        Split(mult, out double mm, out int em);
        return FromMantExp(mc * mm, ec + em);
    }

    public static BigScore operator +(BigScore a, BigScore b)
    {
        if (!a._isBig && !b._isBig)
        {
            long s = a._small + b._small;
            if (s < ExactLimit) return new BigScore(s);
            return FromMantExp(s, 0);
        }
        a.ToMantExp(out double ma, out int ea);
        b.ToMantExp(out double mb, out int eb);
        if (ma == 0) return b;
        if (mb == 0) return a;
        if (ea < eb)
        {
            (ma, mb) = (mb, ma);
            (ea, eb) = (eb, ea);
        }
        int diff = ea - eb;
        // Beyond 17 digits the smaller term cannot change a double mantissa.
        if (diff > 17) return FromMantExp(ma, ea);
        return FromMantExp(ma + mb * Math.Pow(10, -diff), ea);
    }

    public double ToDouble()
    {
        if (!_isBig) return _small;
        return _mantissa * Math.Pow(10, _exponent);
    }

    public int CompareTo(BigScore other)
    {
        if (!_isBig && !other._isBig) return _small.CompareTo(other._small);
        ToMantExp(out double ma, out int ea);
        other.ToMantExp(out double mb, out int eb);
        if (ma == 0 || mb == 0) return ma.CompareTo(mb);
        if (ea != eb) return ea.CompareTo(eb);
        return ma.CompareTo(mb);
    }

    public bool Equals(BigScore other) => CompareTo(other) == 0;
    public override bool Equals(object? obj) => obj is BigScore o && Equals(o);
    public override int GetHashCode() => _isBig ? HashCode.Combine(_mantissa, _exponent) : _small.GetHashCode();
    public static bool operator ==(BigScore a, BigScore b) => a.Equals(b);
    public static bool operator !=(BigScore a, BigScore b) => !a.Equals(b);
    public static bool operator <(BigScore a, BigScore b) => a.CompareTo(b) < 0;
    public static bool operator >(BigScore a, BigScore b) => a.CompareTo(b) > 0;
    public static bool operator <=(BigScore a, BigScore b) => a.CompareTo(b) <= 0;
    public static bool operator >=(BigScore a, BigScore b) => a.CompareTo(b) >= 0;

    /// <summary>
    /// Display format (GAMELOGIC §6.4): full digits with separators below <paramref name="scientificThreshold"/>,
    /// otherwise "1.23e12". Pass the values from Tuning.Display. Allocates a string: call only when the value changes.
    /// </summary>
    public string ToDisplayString(double scientificThreshold, int decimals)
    {
        if (!_isBig && _small < scientificThreshold)
            return _small.ToString("N0", CultureInfo.InvariantCulture);
        ToMantExp(out double m, out int e);
        double scale = Math.Pow(10, decimals);
        m = Math.Round(m * scale) / scale;
        if (m >= 10)
        {
            m /= 10;
            e++;
        }
        return m.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)
               + "e" + e.ToString(CultureInfo.InvariantCulture);
    }

    public override string ToString()
    {
        if (!_isBig) return _small.ToString(CultureInfo.InvariantCulture);
        return _mantissa.ToString("R", CultureInfo.InvariantCulture) + "e" + _exponent.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Platform-independent hash input (replay state hashes): the exact stored representation.</summary>
    internal ulong StableHash(ulong h) =>
        _isBig
            ? Hash64.Combine(h, BitConverter.DoubleToInt64Bits(_mantissa), _exponent)
            : Hash64.Combine(h, _small, -1);

    /// <summary>Inverse of <see cref="ToString"/> (saves): "123" or "1.2345e17", restored bit for bit.</summary>
    public static BigScore Parse(string text)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        int e = text.IndexOf('e');
        if (e < 0) return FromLong(long.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture));
        double m = double.Parse(text.AsSpan(0, e), NumberStyles.Float, CultureInfo.InvariantCulture);
        int exp = int.Parse(text.AsSpan(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        if (!(m >= 1 && m < 10)) throw new FormatException("BigScore mantissa must be in [1, 10): " + text);
        return new BigScore(m, exp);
    }

    private void ToMantExp(out double m, out int e)
    {
        if (_isBig)
        {
            m = _mantissa;
            e = _exponent;
            return;
        }
        Split(_small, out m, out e);
    }

    private static void Split(double v, out double m, out int e)
    {
        if (v == 0)
        {
            m = 0;
            e = 0;
            return;
        }
        e = (int)Math.Floor(Math.Log10(v));
        m = v / Math.Pow(10, e);
        if (m >= 10) { m /= 10; e++; }
        else if (m < 1) { m *= 10; e--; }
    }

    private static BigScore FromMantExp(double m, int e)
    {
        Split(m, out double mm, out int ee);
        int exp = e + ee;
        // Keep exact representation whenever the value fits again.
        if (exp < 15)
        {
            double v = mm * Math.Pow(10, exp);
            if (v < ExactLimit) return new BigScore((long)Math.Floor(v));
        }
        return new BigScore(mm, exp);
    }
}
