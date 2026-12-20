// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Clustering.for_AppendBenchmarks;

public class when_selecting_artifacts : Specification
{
    public static TheoryData<string> Benchmarks => [nameof(AppendBenchmark), nameof(AppendManyBenchmark)];

    [Theory, MemberData(nameof(Benchmarks))] void should_register_only_the_pre_profile_reactor(string benchmark) => ArtifactsFor(benchmark).Reactors.ShouldContainOnly(typeof(BenchmarkReactor));
    [Theory, MemberData(nameof(Benchmarks))] void should_register_only_the_pre_profile_projection(string benchmark) => ArtifactsFor(benchmark).Projections.ShouldContainOnly(typeof(BenchmarkProjection));
    [Theory, MemberData(nameof(Benchmarks))] void should_register_only_the_pre_profile_model_bound_projections(string benchmark) => ArtifactsFor(benchmark).ModelBoundProjections.ShouldContainOnly(typeof(BenchmarkMaterializedReadModel), typeof(BenchmarkPassiveReadModel));
    [Theory, MemberData(nameof(Benchmarks))] void should_register_only_the_pre_profile_reducers(string benchmark) => ArtifactsFor(benchmark).Reducers.ShouldContainOnly(typeof(BenchmarkReducer), typeof(BenchmarkPassiveReducer));
    [Theory, MemberData(nameof(Benchmarks))] void should_register_no_read_model_reactors(string benchmark) => ArtifactsFor(benchmark).ReadModelReactors.ShouldBeEmpty();
    [Theory, MemberData(nameof(Benchmarks))] void should_keep_the_benchmark_events(string benchmark) => ArtifactsFor(benchmark).EventTypes.ShouldContain(typeof(BenchmarkEvent));

    static IClientArtifactsProvider ArtifactsFor(string benchmark) => benchmark switch
    {
        nameof(AppendBenchmark) => AppendBenchmark.ArtifactsProvider,
        nameof(AppendManyBenchmark) => AppendManyBenchmark.ArtifactsProvider,
        _ => throw new ArgumentOutOfRangeException(nameof(benchmark), benchmark, "Unknown benchmark")
    };
}
