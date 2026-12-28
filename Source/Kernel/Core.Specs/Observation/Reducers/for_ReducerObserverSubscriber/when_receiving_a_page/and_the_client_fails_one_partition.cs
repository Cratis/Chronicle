// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_a_page;

/// <summary>
/// The pipeline writes no state for a failed or unknown answer, so the reported position is not passed on.
/// </summary>
[PerFactSpecificationLifecycle]
public class and_the_client_fails_one_partition : given.a_page_subscriber
{
    [Theory]
    [InlineData(ObserverSubscriberState.Failed)]
    [InlineData(ObserverSubscriberState.None)]
    public async Task should_report_nothing_handled_for_that_partition(ObserverSubscriberState state)
    {
        _clientResults["second"] = new(new(state, 2UL, ["boom"], string.Empty), null);

        await Deliver();

        ResultFor("second").State.ShouldEqual(state);
        ResultFor("second").LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
        ResultFor("first").State.ShouldEqual(ObserverSubscriberState.Ok);
    }
}
