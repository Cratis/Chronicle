// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_events;

public class and_the_result_is_unknown : given.a_subscriber_with_a_change
{
    protected override ObserverSubscriberState ResultState => ObserverSubscriberState.None;

    Task Because() => ReceiveEvents();

    [Fact] void should_preserve_the_subscribers_answer() => _result.State.ShouldEqual(ObserverSubscriberState.None);
    [Fact] void should_report_nothing_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
}
