// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Events.Constraints;
using Cratis.Chronicle.Contracts.EventSources;
using Cratis.Chronicle.Contracts.EventStores;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Namespaces;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Shape.for_ShapeSession;

public class when_listing_requests_for_a_namespace : Specification
{
    ShapeContracts _contracts = null!;
    ShapeSession _session = null!;

    void Establish() => _contracts = ShapeContracts.Create(ShapeCatalog.Generate(ShapeProfiles.Load(ShapeProfiles.Tenth)), "synthetic", "InMemory");

    void Because() => _session = _contracts.SessionFor("namespace-03", "connection-a", "shape");

    [Fact]
    void should_send_event_types_and_event_sources_before_read_models_and_read_models_before_constraints_projections_and_observers()
    {
        _session.Waves.Select(wave => wave.Kind).ShouldEqual([ShapeWaveKind.Store, ShapeWaveKind.Namespace, ShapeWaveKind.Types, ShapeWaveKind.ReadModels, ShapeWaveKind.Observers]);
        WaveOf<RegisterEventTypesRequest>().ShouldEqual(ShapeWaveKind.Types);
        WaveOf<RegisterEventSourcesRequest>().ShouldEqual(ShapeWaveKind.Types);
        WaveOf<RegisterManyRequest>().ShouldEqual(ShapeWaveKind.ReadModels);
        WaveOf<RegisterConstraintsRequest>().ShouldEqual(ShapeWaveKind.Observers);
        WaveOf<RegisterRequest>().ShouldEqual(ShapeWaveKind.Observers);
        WaveOf<RegisterReactor>().ShouldEqual(ShapeWaveKind.Observers);
        WaveOf<RegisterReducer>().ShouldEqual(ShapeWaveKind.Observers);
    }

    [Fact]
    void should_ensure_the_event_store_before_the_namespace()
    {
        _session.Waves[0].Requests.Single().ShouldBeOfExactType<EnsureEventStoreRequest>();
        ((EnsureEventStoreRequest)_session.Waves[0].Requests[0]).Name.ShouldEqual("synthetic");
        var @namespace = (EnsureNamespaceRequest)_session.Waves[1].Requests.Single();
        (@namespace.EventStore, @namespace.Namespace).ShouldEqual(("synthetic", "namespace-03"));
    }

    [Fact]
    void should_carry_the_namespace_on_every_observer_registration()
    {
        var namespaces = _session.Requests.OfType<RegisterReactor>().Select(request => request.Namespace)
            .Concat(_session.Requests.OfType<RegisterReducer>().Select(request => request.Namespace));
        namespaces.Distinct().ShouldEqual(["namespace-03"]);
    }

    [Fact]
    void should_carry_the_connection_on_every_observer_and_projection_registration()
    {
        var connections = _session.Requests.OfType<RegisterReactor>().Select(request => request.ConnectionId)
            .Concat(_session.Requests.OfType<RegisterReducer>().Select(request => request.ConnectionId))
            .Append(_session.Requests.OfType<RegisterRequest>().Single().ConnectionId);
        connections.Distinct().ShouldEqual(["connection-a"]);
    }

    [Fact]
    void should_carry_the_registrant_on_the_projection_registration() => _session.Requests.OfType<RegisterRequest>().Single().Registrant.ShouldEqual("shape");

    ShapeWaveKind WaveOf<T>() => _session.Waves.Single(wave => wave.Requests.OfType<T>().Any()).Kind;
}
