// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using NSubstitute.Extensions;
using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_a_page;

public class and_a_write_from_an_earlier_run_fails : given.a_page_subscriber
{
    ObserverSubscriberResult _result;

    void Establish()
    {
        var context = ProjectionEventContext.Empty(Substitute.For<IObjectComparer>(), _events[2]);
        context.AddFailedPartition(new FailedPartition("parent", 1UL));
        _cachedPipeline.Configure().Handle(_events[2]).Returns(context);
    }

    async Task Because() => _result = await _subscriber.OnNextPage(_events, new(null));

    [Fact] void should_return_failed() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_name_the_partition_of_the_failed_write() => _result.FailedPartition.ShouldEqual((Key)"parent");
    [Fact] void should_name_the_event_whose_write_failed() => _result.FailedAt.ShouldEqual((EventSequenceNumber)1UL);
    [Fact] void should_not_count_the_failed_event_or_later_events_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
}
