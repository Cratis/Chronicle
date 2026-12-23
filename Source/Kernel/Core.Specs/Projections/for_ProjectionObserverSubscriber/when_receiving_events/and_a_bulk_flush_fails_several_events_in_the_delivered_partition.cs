// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_events;

public class and_a_bulk_flush_fails_several_events_in_the_delivered_partition : given.a_subscriber_receiving_bulk_results
{
    void Establish()
    {
        _event = _event with { Context = _event.Context with { SequenceNumber = 5UL } };
        _cachedPipeline.Handle(Arg.Any<AppendedEvent>()).Returns(call =>
        {
            var context = ContextFor(call.Arg<AppendedEvent>());
            context.AddFailedPartition(new FailedPartition(_partition, 4UL));
            context.AddFailedPartition(new FailedPartition(_partition, 2UL));
            return context;
        });
    }

    async Task Because() => _result = await _subscriber.OnNext(_partition, [_event], new(_event.Context.SequenceNumber));

    [Fact] void should_name_the_delivered_partition() => _result.FailedPartition.ShouldEqual(_partition);
    [Fact] void should_name_the_first_event_whose_write_failed() => _result.FailedAt.ShouldEqual((EventSequenceNumber)2UL);
}
