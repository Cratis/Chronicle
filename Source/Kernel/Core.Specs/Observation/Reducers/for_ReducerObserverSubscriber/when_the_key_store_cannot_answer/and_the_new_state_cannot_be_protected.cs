// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_key_store_cannot_answer;

public class and_the_new_state_cannot_be_protected : given.a_subscriber_over_protected_state
{
    ObserverSubscriberResult _firstAttempt;
    ObserverSubscriberResult _nextAttempt;
    string _storedAfterTheFirstAttempt;
    string _savedValues;

    void Establish() => _whenTheClientReduces = _protected.FailAtTheFence;

    async Task Because()
    {
        _firstAttempt = await Deliver();
        _storedAfterTheFirstAttempt = StoredFor(Partition);

        _protected.Recover();
        _whenTheClientReduces = () => { };
        _nextAttempt = await Deliver();
        _savedValues = await _protected.ReleasedAsJson(_sink.Collection[Partition]);
    }

    [Fact] void should_write_nothing_at_first() => _storedAfterTheFirstAttempt.ShouldEqual(_storedBefore);
    [Fact] void should_fail_for_the_unavailable_content() => _firstAttempt.Kind.ShouldEqual(FailureKind.ProtectedContentUnavailable);
    [Fact] void should_report_nothing_as_handled_at_first() => _firstAttempt.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_succeed_on_the_next_attempt() => _nextAttempt.State.ShouldEqual(ObserverSubscriberState.Ok);

    [Fact] void should_save_the_right_values_on_the_next_attempt() => _savedValues.ShouldEqual(
        _protected.AsJson(Suspended(given.ProtectedReadModelState.Values("ada@example.com", "subject-secret", "global-secret"))));
}
