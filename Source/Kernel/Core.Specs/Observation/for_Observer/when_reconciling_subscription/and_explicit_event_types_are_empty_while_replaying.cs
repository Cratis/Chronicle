// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_reconciling_subscription;

public class and_explicit_event_types_are_empty_while_replaying : given.a_replaying_projection
{
    Task Establish() => _observer.Subscribe<NullObserverSubscriber>(ObserverType.Projection, [], SiloAddress.Zero);

    Task Because() => _observer.ReconcileSubscription<NullObserverSubscriber>(ObserverType.Projection, [EventType.Unknown], SiloAddress.Zero, false);

    [Fact] async Task should_replace_the_deferred_subscription() => (await _observer.GetSubscription()).EventTypes.ShouldContainOnly(EventType.Unknown);
    [Fact] async Task should_resume_the_replay() => await _jobsManager.Received(1).Resume(_replayJob);
}
