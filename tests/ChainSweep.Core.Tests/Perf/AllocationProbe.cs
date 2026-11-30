using System;
using System.Runtime;

namespace ChainSweep.Core.Tests.Perf;

/// <summary>
/// Measures bytes allocated on the current thread with garbage collection blocked. A GC during the
/// measurement can skew the per-thread counter by up to one allocation quantum (~8 KB), which made the
/// zero-allocation tests flaky even though the same seed replays the same moves.
/// </summary>
internal static class AllocationProbe
{
    private const long NoGcBudgetBytes = 16 * 1024 * 1024;

    public static long Begin()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        if (!GC.TryStartNoGCRegion(NoGcBudgetBytes))
            throw new InvalidOperationException("Could not start a no-GC region for the allocation measurement.");
        return GC.GetAllocatedBytesForCurrentThread();
    }

    public static long End(long before)
    {
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (GCSettings.LatencyMode == GCLatencyMode.NoGCRegion)
            GC.EndNoGCRegion();
        return allocated;
    }
}
