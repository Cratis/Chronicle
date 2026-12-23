// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Specifications;
using Cratis.Types;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Clustering.for_BenchmarkAssemblyDiscovery;

public class when_the_benchmark_assembly_is_already_discovered : Specification
{
    BenchmarkAssemblyDiscovery _discovery = null!;
    Assembly[] _assemblies = [];
    Type[] _types = [];

    void Establish() => _discovery = new(new BenchmarkAssemblyDiscovery(new CompositeAssemblyProvider()));

    void Because()
    {
        _assemblies = [.. _discovery.Assemblies];
        _types = [.. _discovery.DefinedTypes];
    }

    [Fact] void should_include_each_assembly_once() => _assemblies.Length.ShouldEqual(_assemblies.Distinct().Count());
    [Fact] void should_include_each_type_once() => _types.Length.ShouldEqual(_types.Distinct().Count());
}
