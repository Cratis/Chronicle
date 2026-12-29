// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_a_retry_is_bound_to_a_replay : given.a_performing_job_step
{
    ObserverSubscriberContext _context;

    void Establish()
    {
        _performState.EpisodeId = new(Guid.NewGuid());
        _performState.ReplayEpoch = new(Guid.NewGuid());
        _performState.EventObservationState = EventObservationState.Replay;
        _observerSubscriber
            .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Do<ObserverSubscriberContext>(context => _context = context))
            .Returns(Task.FromResult(ObserverSubscriberResult.Ok(first_event_sequence_number)));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_deliver_the_events_as_a_retry() => _context.Origin.ShouldEqual(ObservationOrigin.Retry);
}
