// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.in_replay;

public class and_the_subscriber_has_no_bulk_window : given.a_performing_job_step
{
    Task Because() => _jobStep.InvokePerformStep(_performState);

    [Fact] void should_not_ask_for_the_windows_of_a_reducer() => _observerServiceClient.DidNotReceive().FlushAllFor(Arg.Is<ObserverDetails>(_ => _.Type == ObserverType.Reducer), Arg.Any<bool>());
    [Fact] void should_move_to_the_last_handled_event() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)3UL);
}
