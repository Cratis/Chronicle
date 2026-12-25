// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_a_page;

public class and_the_client_reports_an_event_it_was_not_sent : given.a_page_subscriber
{
    void Establish() => _clientResults["first"] = new(ObserverSubscriberResult.Ok(uint.MaxValue), null);

    Task Because() => Deliver();

    [Fact] void should_report_nothing_of_that_partition_as_handled() => ResultFor("first").LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_keep_the_answer_of_the_other_partition() => ResultFor("second").LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)2UL);
}
