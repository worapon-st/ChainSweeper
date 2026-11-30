using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

namespace ChainSweep.Bench;

public static class Program
{
    public static void Main(string[] args)
    {
        // In-process + ShortRun: finishes in a few minutes and runs on whatever runtime RollForward picked
        // (no per-benchmark project build for an exact TFM). Budgets: ARCHITECTURE.md §12.1.
        var config = DefaultConfig.Instance
            .AddJob(Job.ShortRun.WithToolchain(InProcessEmitToolchain.Instance))
            .AddDiagnoser(MemoryDiagnoser.Default)
            .AddColumn(StatisticColumn.Median, StatisticColumn.P95);
        // M8: the Endless world-data budget is a whole-session number, not a per-op timing, so it is checked directly.
        bool memoryOk = FieldMemoryCheck.Run();
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
        if (!memoryOk)
        {
            System.Console.WriteLine("FieldMemoryCheck: over budget");
            System.Environment.ExitCode = 1;
        }
    }
}
