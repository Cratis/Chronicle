// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Cratis.Chronicle.Benchmarks.ContainerProfile;

namespace Cratis.Chronicle.Benchmarks;

#pragma warning disable IDE0210 // A namespaced entry point avoids a type-discovery collision with the server's Program.

/// <summary>
/// Runs the selected benchmarks and reports their outcome, with an opt-in container profiling command.
/// </summary>
internal static class Program
{
    static async Task<int> Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--container-profile")
        {
            return await ProfileCli.Run(args[1..]);
        }

        var benchmarkArguments = HasFilter(args) ? args : ["--filter", "*", .. args];
        var config = Configuration();
        var summaries = await BenchmarkSwitcher.FromAssembly(typeof(AppendBenchmark).Assembly).RunAsync(benchmarkArguments, config);

        return BenchmarkRunOutcome.ExitCodeFor(summaries, Console.Error);
    }

    static ManualConfig? Configuration()
    {
        if (Environment.GetEnvironmentVariable("CRATIS_BENCHMARK_INPROCESS") == "1")
        {
            return ManualConfig.Create(DefaultConfig.Instance).AddJob(Job.Default.WithToolchain(InProcessEmitToolchain.Default).WithWarmupCount(3).WithIterationCount(15).AsMutator());
        }
        if (Environment.GetEnvironmentVariable("CRATIS_BENCHMARK_SERIAL_BUILD") == "1")
        {
            return WithRoomToBuild(ManualConfig.Create(DefaultConfig.Instance).AddJob(Job.Default.WithMsBuildArguments("-m:1", "-p:BuildInParallel=false").AsMutator()));
        }

        return WithRoomToBuild(ManualConfig.Create(DefaultConfig.Instance));
    }

    /// <summary>
    /// Gives each benchmark build room to finish. Each benchmark is built as its own project that restores and compiles the kernel
    /// and the clients; BenchmarkDotNet's default of two minutes is not met on a shared runner, so every case was reported as NA.
    /// </summary>
    /// <param name="config">The configuration to extend.</param>
    /// <returns>The configuration with a longer build timeout.</returns>
    static ManualConfig WithRoomToBuild(ManualConfig config) => config.WithBuildTimeout(TimeSpan.FromMinutes(15));

    static bool HasFilter(string[] arguments) =>
        arguments.Any(argument =>
            argument.Equals("--filter", StringComparison.Ordinal) ||
            argument.StartsWith("--filter=", StringComparison.Ordinal));
}
