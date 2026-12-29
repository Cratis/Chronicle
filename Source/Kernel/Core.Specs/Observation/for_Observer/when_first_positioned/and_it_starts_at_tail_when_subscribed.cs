// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.given;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_first_positioned;

public class and_it_starts_at_tail_when_subscribed : a_new_observer_with_a_pending_tail_request
{
    readonly RecordingObserverLogger _logs = new();

    protected override ILogger<Observer> CreateLogger() => _logs;

    Task Because() => _observer.Subscribe<IClientOwnedObserverSubscriber>(ObserverType.Reactor, [], SiloAddress.Zero);

    [Fact] void should_record_the_position_applied_at_subscription() =>
        _logs.StructuredInformation("ObserverFirstPositioned").Single()["StartPosition"].ShouldEqual(_persistedStateStorage!.PersistedState.NextEventSequenceNumber.Value);
}
