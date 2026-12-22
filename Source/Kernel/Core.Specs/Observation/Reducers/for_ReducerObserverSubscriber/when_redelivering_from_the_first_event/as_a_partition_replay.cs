// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_redelivering_from_the_first_event;

public class as_a_partition_replay : given.a_row_behind_the_held_events
{
    Task Because() => Deliver(LastHeldEvent, ObservationOrigin.Replay);

    [Fact] void should_deliver_the_events_in_one_batch() => _batches.ShouldContainOnly(LastHeldEvent);
    [Fact] void should_report_the_last_event_as_handled() => _result.LastSuccessfulObservation.Value.ShouldEqual((ulong)LastHeldEvent);
    [Fact] void should_fold_every_event_once() => Count.ShouldEqual(LastHeldEvent);
}
