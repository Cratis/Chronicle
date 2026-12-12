// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_ProductionEventsInRehearsals;

public class when_a_reactor_fails_on_the_rehearsal_s_event : given.a_rehearsal_batch
{
    ObserverSubscriberResult _result;

    void Because() => _result = ProductionEventsInRehearsals.Settled(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable), [_batch[1]], _batch);

    [Fact] void should_keep_the_failure() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_not_count_production_s_events_after_it_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
}
