// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;

public class when_a_partition_page_has_mixed_results : Specification
{
    [Theory]
    [InlineData(ObserverSubscriberState.Ok, ObserverSubscriberState.None, "unknown")]
    [InlineData(ObserverSubscriberState.Deferred, ObserverSubscriberState.None, "deferred")]
    [InlineData(ObserverSubscriberState.Deferred, ObserverSubscriberState.Disconnected, "disconnected")]
    [InlineData(ObserverSubscriberState.Failed, ObserverSubscriberState.Disconnected, "failed")]
    public async Task should_record_one_measurement_with_the_mixed_page_outcome(ObserverSubscriberState first, ObserverSubscriberState second, string outcome)
    {
        using var telemetry = new subscriber_call_measurements();
        var subscriber = Substitute.For<IObserverPartitionPageSubscriber>();
        var page = new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
        {
            ["first"] = new(first, EventSequenceNumber.First, [], string.Empty),
            ["second"] = new(second, EventSequenceNumber.First, [], string.Empty),
            ["unrequested"] = ObserverSubscriberResult.Failed(EventSequenceNumber.First)
        });
        subscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>()).Returns(page);

        var result = await subscriber.OnNextPartitionsWithin(TimeSpan.Zero, [new("first", []), new("second", [])], new(null), telemetry.Measurement);

        result.ShouldEqual(page);
        telemetry.Outcomes.Single().ShouldEqual(outcome);
    }
}
