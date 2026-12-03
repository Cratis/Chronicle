// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;

public class when_a_partition_page_times_out : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_record_the_duration_as_timed_out(bool orleans_times_out)
    {
        using var telemetry = new subscriber_call_measurements();
        var neverAnswers = new TaskCompletionSource<ObserverPageResult>();
        var subscriber = Substitute.For<IObserverPartitionPageSubscriber>();
        subscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(orleans_times_out ? Task.FromException<ObserverPageResult>(new TimeoutException()) : neverAnswers.Task);

        var error = await Catch.Exception(() => subscriber.OnNextPartitionsWithin(TimeSpan.FromMilliseconds(1), [new("partition", [])], new(null), telemetry.Measurement));
        neverAnswers.TrySetCanceled();

        error.ShouldBeOfExactType<SubscriberCallTimedOut>();
        telemetry.Outcomes.Single().ShouldEqual("timed_out");
    }
}
