// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Cratis.Types;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Clustering.for_BenchmarkAssemblyDiscovery;

public class when_the_benchmark_assembly_is_not_discovered : Specification
{
    BenchmarkAssemblyDiscovery _discovery = null!;
    DefaultClientArtifactsProvider _artifacts = null!;

    void Establish() => _discovery = new(new CompositeAssemblyProvider());

    void Because() => _artifacts = new(_discovery);

    [Fact] void should_include_the_client_assembly() => _discovery.Assemblies.ShouldContain(typeof(ChronicleClient).Assembly);
    [Fact] void should_find_the_benchmark_events() => _artifacts.EventTypes.ShouldContain(typeof(BenchmarkEvent));
    [Fact] void should_find_the_benchmark_reactor() => _artifacts.Reactors.ShouldContain(typeof(BenchmarkReactor));
    [Fact] void should_find_the_benchmark_reducer() => _artifacts.Reducers.ShouldContain(typeof(BenchmarkReducer));
    [Fact] void should_find_the_benchmark_projection() => _artifacts.Projections.ShouldContain(typeof(BenchmarkProjection));
    [Fact] void should_find_the_benchmark_read_model() => _artifacts.ModelBoundProjections.ShouldContain(typeof(BenchmarkMaterializedReadModel));
}
