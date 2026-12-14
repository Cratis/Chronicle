// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using Cratis.Chronicle.Benchmarks.SqlEventStorage;

var config = DefaultConfig.Instance.AddJob(Job.Default.WithWarmupCount(3).WithIterationCount(15).AsDefault());
var summaries = (await BenchmarkSwitcher.FromAssembly(typeof(EventSequenceStorageBenchmark).Assembly).RunAsync(args, config)).ToArray();
var failures = summaries.SelectMany(summary => summary.Reports).Count(report => !report.Success || report.ResultStatistics is null);
return summaries.Length > 0 && failures == 0 && summaries.All(summary => !summary.HasCriticalValidationErrors) ? 0 : 1;
