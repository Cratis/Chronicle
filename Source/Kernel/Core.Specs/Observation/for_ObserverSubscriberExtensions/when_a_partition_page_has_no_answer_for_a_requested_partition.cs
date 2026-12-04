// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;

public class when_a_partition_page_has_no_answer_for_a_requested_partition : Specification
{
    [Fact]
    public async Task should_record_the_duration_as_failed()
    {
        using var telemetry = new subscriber_call_measurements();
        var subscriber = Substitute.For<IObserverPartitionPageSubscriber>();
        var page = new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
        {
            ["answered"] = ObserverSubscriberResult.Ok(EventSequenceNumber.First)
        });
        subscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>()).Returns(page);

        var result = await subscriber.OnNextPartitionsWithin(TimeSpan.Zero, [new("answered", []), new("missing", [])], new(null), telemetry.Measurement);

        result.ShouldEqual(page);
        telemetry.Outcomes.Single().ShouldEqual("failed");
    }
}
