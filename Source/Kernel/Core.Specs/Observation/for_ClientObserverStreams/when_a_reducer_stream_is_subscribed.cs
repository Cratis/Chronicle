// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_ClientObserverStreams;

public class when_a_reducer_stream_is_subscribed : given.a_client_observer_streams
{
    bool _live;

    void Establish() => _reducerMediator.Subscribe(observer.ObserverId, connection, observer.EventStore, observer.Namespace, _reducerTarget);

    void Because() => _live = _streams.IsLive(observer, ObserverType.Reducer, connection);

    [Fact] void should_be_live() => _live.ShouldBeTrue();
}
