// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Shape.for_ShapeSession;

public class when_measuring_twice : Specification
{
    ShapeMessageMeasure _first = null!;
    ShapeMessageMeasure _second = null!;
    ShapeMessageMeasure _differentNamespace = null!;

    void Because()
    {
        _first = CreateContracts().SessionFor("namespace-00", "connection-a", "shape").Measure();
        var contracts = CreateContracts();
        _second = contracts.SessionFor("namespace-00", "connection-a", "shape").Measure();
        _differentNamespace = contracts.SessionFor("namespace-01", "connection-a", "shape").Measure();
    }

    [Fact] void should_measure_identical_wire_bytes_for_equal_inputs() => _second.ShouldEqual(_first);
    [Fact] void should_change_the_digest_for_another_namespace() => _differentNamespace.Digest.ShouldNotEqual(_first.Digest);
    [Fact] void should_keep_the_message_count_for_another_namespace() => _differentNamespace.Messages.ShouldEqual(_first.Messages);

    static ShapeContracts CreateContracts() => ShapeContracts.Create(ShapeCatalog.Generate(ShapeProfiles.Load(ShapeProfiles.Tenth)), "synthetic", "InMemory");
}
