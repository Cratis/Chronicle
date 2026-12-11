// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Shape.for_ShapeContracts;

public class when_emitting_the_full_profile(ITestOutputHelper output) : Specification
{
    ShapeProfile _profile = null!;
    ShapeSession[] _sessions = null!;

    void Establish() => _profile = ShapeProfiles.Load(ShapeProfiles.Full);

    void Because()
    {
        var catalog = ShapeCatalog.Generate(_profile);
        var contracts = ShapeContracts.Create(catalog, "synthetic", "InMemory");
        _sessions = [.. catalog.Namespaces.Select(name => contracts.SessionFor(name, "connection-a", "shape"))];
    }

    [Fact]
    void should_register_12376_observers_across_the_namespaces() => _sessions.SelectMany(session => session.Requests).Sum(request => request switch
    {
        RegisterRequest projections => projections.Projections.Count,
        RegisterReactor or RegisterReducer => 1,
        _ => 0
    }).ShouldEqual(12_376);

    [Fact]
    void should_batch_617_read_models() => _sessions[0].Requests.OfType<RegisterManyRequest>().Single().ReadModels.Count.ShouldEqual(617);

    [Fact]
    void should_measure_the_session_on_the_wire()
    {
        var measures = _sessions.Select(session => session.Measure()).ToArray();
        var measure = measures[0];
        measure.Messages.ShouldEqual(_sessions[0].Requests.Count());
        (measure.Bytes > 0).ShouldBeTrue();
        output.WriteLine($"profile={_profile.Name} messages={measure.Messages} bytes={measure.Bytes} digest={measure.Digest} totalBytes={measures.Sum(item => item.Bytes)}");
    }
}
