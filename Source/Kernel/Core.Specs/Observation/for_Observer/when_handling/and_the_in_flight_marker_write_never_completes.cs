// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_the_in_flight_marker_write_never_completes : given.an_observer_whose_handling_write_stalls
{
    Exception? _error;

    void Establish() => _stateWrite.Block = true;

    async Task Because()
    {
        try
        {
            _error = await HandleWhileTheWriteStalls();
        }
        finally
        {
            _stateWrite.Release.TrySetResult();
        }
    }

    [Fact] void should_fail_with_an_unknown_save_outcome() => _error.ShouldBeOfExactType<ObserverStateSaveOutcomeUnknown>();
    [Fact] void should_report_a_timeout_as_the_cause() => _error!.InnerException.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_have_held_the_in_flight_marker() => MarkerHeld.ShouldBeTrue();
    [Fact] void should_not_invoke_the_subscriber() => _subscriber.DidNotReceive().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_request_deactivation() => DeactivationRequests.ShouldEqual(1);
}
