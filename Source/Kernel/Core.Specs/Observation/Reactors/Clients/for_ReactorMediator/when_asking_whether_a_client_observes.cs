// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation.Reactors;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ReactorMediator;

public class when_asking_whether_a_client_observes : given.a_reactor_mediator_with_helpers
{
    bool _whileRegistered;
    bool _afterDisconnecting;

    void Because()
    {
        Register(_first, _firstReplay);
        _whileRegistered = IsObserving();
        Disconnect(_first, _firstReplay);
        _afterDisconnecting = IsObserving();
    }

    [Fact] void should_observe_while_the_stream_is_registered() => _whileRegistered.ShouldBeTrue();
    [Fact] void should_not_observe_after_the_stream_disconnected() => _afterDisconnecting.ShouldBeFalse();

    bool IsObserving() =>
        _mediator.IsObserving(new ReactorId("reactor"), new ConnectionId("connection"), new EventStoreName("store"), new EventStoreNamespaceName("namespace"));
}
