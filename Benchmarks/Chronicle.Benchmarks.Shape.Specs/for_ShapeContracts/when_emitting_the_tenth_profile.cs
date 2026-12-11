// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Events.Constraints;
using Cratis.Chronicle.Contracts.EventSources;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Shape.for_ShapeContracts;

public class when_emitting_the_tenth_profile(ITestOutputHelper output) : Specification
{
    ShapeProfile _profile = null!;
    ShapeCatalog _catalog = null!;
    ShapeSession[] _sessions = null!;
    object[] _requests = null!;

    void Establish()
    {
        _profile = ShapeProfiles.Load(ShapeProfiles.Tenth);
        _catalog = ShapeCatalog.Generate(_profile);
    }

    void Because()
    {
        var contracts = ShapeContracts.Create(_catalog, "synthetic", "InMemory");
        _sessions = [.. _catalog.Namespaces.Select(name => contracts.SessionFor(name, "connection-a", "shape"))];
        _requests = [.. _sessions[0].Requests];
    }

    [Fact] void should_batch_the_catalog_event_types() => _requests.OfType<RegisterEventTypesRequest>().Single().Types.Count().ShouldEqual(_profile.EventTypes);
    [Fact] void should_batch_the_explicit_event_sources() => _requests.OfType<RegisterEventSourcesRequest>().Single().Sources.Count().ShouldEqual(_catalog.EventSourceTypes.Count(group => group.IsExplicit));
    [Fact] void should_batch_the_catalog_read_models() => _requests.OfType<RegisterManyRequest>().Single().ReadModels.Count.ShouldEqual(_profile.ReadModels);
    [Fact] void should_batch_the_catalog_constraints() => _requests.OfType<RegisterConstraintsRequest>().Single().Constraints.Count.ShouldEqual(_profile.Constraints);
    [Fact] void should_batch_the_catalog_projections() => _requests.OfType<RegisterRequest>().Single().Projections.Count.ShouldEqual(_profile.Projections);
    [Fact] void should_send_one_request_per_reactor() => _requests.OfType<RegisterReactor>().Count().ShouldEqual(_profile.Reactors);
    [Fact] void should_send_one_request_per_reducer() => _requests.OfType<RegisterReducer>().Count().ShouldEqual(_profile.Reducers);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_preserve_the_catalog_share_of_complex_projections(bool children)
    {
        var projections = _requests.OfType<RegisterRequest>().Single().Projections;
        var actual = projections.Count(projection => children ? projection.Children.Count > 0 : projection.Join.Count > 0);
        var expected = _catalog.Projections.Count(projection => children ? !projection.ChildEventTypeIds.IsEmpty : !projection.JoinEventTypeIds.IsEmpty);
        actual.ShouldEqual(expected);
    }

    [Fact]
    void should_link_every_read_model_to_its_observer()
    {
        var targets = _requests.OfType<RegisterRequest>().Single().Projections
            .Select(projection => (ReadModelObserverType.Projection, projection.Identifier, projection.ReadModel))
            .Concat(_requests.OfType<RegisterReducer>().Select(request => (ReadModelObserverType.Reducer, request.Reducer.ReducerId, request.Reducer.ReadModel)))
            .ToHashSet();
        var models = _requests.OfType<RegisterManyRequest>().Single().ReadModels;
        models.All(model => targets.Contains((model.ObserverType, model.ObserverIdentifier, model.Type.Identifier))).ShouldBeTrue();
    }

    [Fact]
    void should_register_1246_observers_across_the_namespaces() => _sessions.SelectMany(session => session.Requests).Sum(request => request switch
    {
        RegisterRequest projections => projections.Projections.Count,
        RegisterReactor or RegisterReducer => 1,
        _ => 0
    }).ShouldEqual(1_246);

    [Fact]
    void should_measure_the_session_on_the_wire()
    {
        var measure = _sessions[0].Measure();
        measure.Messages.ShouldEqual(_requests.Length);
        (measure.Bytes > 0).ShouldBeTrue();
        output.WriteLine($"profile={_profile.Name} messages={measure.Messages} bytes={measure.Bytes} digest={measure.Digest}");
    }
}
