// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.given;

/// <summary>
/// A performing job step where the subscriber defers the first event of the partition named module.
/// </summary>
public class a_deferred_partition : a_performing_job_step
{
    protected PartitionDeferral _deferral;
    protected Catch<JobStepResult> _result;

    void Establish()
    {
        var now = DateTimeOffset.UtcNow;
        _deferral = new(Guid.NewGuid(), PartitionDeferralReason.RequestedByObserver, now, now.AddMinutes(1), 1UL);
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var partition = call.Arg<Key>();
                var events = call.ArgAt<IEnumerable<AppendedEvent>>(1).ToArray();
                _handledBatches.Add(new(partition, events.Select(_ => _.Context.SequenceNumber).ToArray()));
                return Task.FromResult(partition == (Key)"module"
                    ? new ObserverSubscriberResult(ObserverSubscriberState.Deferred, EventSequenceNumber.Unavailable, [], string.Empty) { Deferral = _deferral }
                    : ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber));
            });
    }

    protected string DeliveriesAsText() => string.Join('|', _handledBatches.Select(_ => $"{_.Partition}:{string.Join(',', _.SequenceNumbers.Select(number => number.Value))}"));
}
