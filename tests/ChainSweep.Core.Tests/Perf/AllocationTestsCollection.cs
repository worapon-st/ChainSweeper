using Xunit;

namespace ChainSweep.Core.Tests.Perf;

/// <summary>Non-parallel collection so the zero-allocation tests run with no other tests in flight.</summary>
[CollectionDefinition(nameof(AllocationTestsCollection), DisableParallelization = true)]
public sealed class AllocationTestsCollection
{
}
