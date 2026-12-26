// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber;

public class when_reading_the_final_page_state_fails : given.a_page_subscriber
{
    ObserverSubscriberResult _result;

    void Establish()
    {
        _removeLast = false;
        _projection.IsEventSourceKeyed.Returns(true);
        _notifier.HasSubscribers().Returns(false, true);
        _cachedPipeline.ReadCurrent(Arg.Any<IReadOnlyCollection<Key>>())
            .Returns(Task.FromException<IReadOnlyList<(Key Key, System.Dynamic.ExpandoObject State)>>(new InvalidOperationException("boom")));
    }

    async Task Because() => _result = await _subscriber.OnNextPage(_events, new(null));

    [Fact] void should_not_fail_the_partition() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_advance_past_the_page() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)3UL);
    [Fact] void should_not_notify() => _notifier.DidNotReceive().NotifyMany(Arg.Any<EventStoreNamespaceName>(), Arg.Any<IReadOnlyList<ReadModelChangeNotification>>());
}
