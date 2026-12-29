// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling_a_page;

[PerFactSpecificationLifecycle]
public class and_more_progress_is_made_after_a_page_throws : given.a_page_that_is_being_settled
{
    void Establish()
    {
        AllowReplay();
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => new ObserverPageResult(call.Arg<IReadOnlyList<ObserverPartitionBatch>>()
                .ToDictionary(_ => _.Partition, _ => ObserverSubscriberResult.Ok(_.Events[^1].Context.SequenceNumber))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_store_progress_past_the_page_that_threw(bool replay)
    {
        var first = Append(10, partition);
        var pending = Append(11, other_partition);
        var last = Append(12, partition);
        _writes.BeforeWrite = () =>
        {
            var inFlight = _writes.PersistedState.InFlightPartitions;
            if (!inFlight.Contains(other_partition) || inFlight.Contains(partition)) return Task.CompletedTask;
            _writes.BeforeWrite = () => Task.CompletedTask;
            return Task.FromException(new IOException("The state could not be stored"));
        };
        var failure = await Catch.Exception(() => _observer.HandlePage([new(partition, [first, last]), new(other_partition, [pending])]));
        failure.ShouldBeOfExactType<IOException>();

        var next = Append(13, partition);
        var furthest = Append(14, other_partition);
        if (replay)
        {
            var jobId = await _observer.Replay();
            jobId.ShouldNotEqual(JobId.NotSet);
            await _observer.Replayed(14UL, null, jobId);
        }
        else
        {
            await _observer.HandlePage([new(other_partition, [pending, furthest]), new(partition, [next])]);
        }

        _writes.PersistedState.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)15UL);
    }
}
