using System;
using ChainSweep.Core.Common;
using ChainSweep.Core.Content;

namespace ChainSweep.Core;

/// <summary>
/// Which rules build this is (ARCHITECTURE §14: a leaderboard re-simulates a replay with the same Core build and rejects
/// a different Core version). <see cref="BuildId"/> = the Core version plus a hash of the embedded rule data, so a
/// changed tuning or content file is a different build too.
/// </summary>
public static class CoreInfo
{
    /// <summary>Bump with every rules change that can change a replay's outcome.</summary>
    public const string Version = "0.8.0";

    private static readonly Lazy<string> Build = new(() =>
    {
        ulong h = Hash64.Combine(0, Version);
        foreach (string name in EmbeddedData.Names)
        {
            string text = EmbeddedData.ReadText(name);
            for (int i = 0; i < text.Length; i += 64)
                h = Hash64.Combine(h, text.Substring(i, Math.Min(64, text.Length - i)));
        }
        return Version + "+" + h.ToString("x16");
    });

    /// <summary>"0.8.0+&lt;16 hex digits of the data hash&gt;".</summary>
    public static string BuildId => Build.Value;
}
