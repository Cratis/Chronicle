// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_ClientObserverStreams;

public class when_the_stream_belongs_to_another_connection_or_observer_or_type : given.a_client_observer_streams
{
    bool _otherConnection;
    bool _otherObserver;
    bool _otherType;

    void Establish() => _reactorMediator.Subscribe(observer.ObserverId, connection, observer.EventStore, observer.Namespace, _reactorTarget);

    void Because()
    {
        _otherConnection = _streams.IsLive(observer, ObserverType.Reactor, "another-connection");
        _otherObserver = _streams.IsLive(observer with { ObserverId = "another-observer" }, ObserverType.Reactor, connection);
        _otherType = _streams.IsLive(observer, ObserverType.Reducer, connection);
    }

    [Fact] void should_not_be_live_for_another_connection() => _otherConnection.ShouldBeFalse();
    [Fact] void should_not_be_live_for_another_observer() => _otherObserver.ShouldBeFalse();
    [Fact] void should_not_be_live_as_another_type() => _otherType.ShouldBeFalse();
}
