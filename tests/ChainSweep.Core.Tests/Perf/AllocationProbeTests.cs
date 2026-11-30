using System;
using Xunit;

namespace ChainSweep.Core.Tests.Perf;

[Collection(nameof(AllocationTestsCollection))]
public sealed class AllocationProbeTests
{
    [Fact]
    public void Probe_StillSeesARealAllocation()
    {
        long before = AllocationProbe.Begin();
        var array = new byte[1000];
        long allocated = AllocationProbe.End(before);
        GC.KeepAlive(array);
        Assert.True(allocated >= 1000, $"probe saw {allocated} B");
    }
}
