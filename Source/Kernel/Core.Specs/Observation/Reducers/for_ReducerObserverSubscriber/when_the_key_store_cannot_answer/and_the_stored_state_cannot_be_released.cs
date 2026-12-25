// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_key_store_cannot_answer;

/// <summary>
/// The key store answers again before a write would happen, so nothing but the hold keeps empty values from being saved.
/// </summary>
public class and_the_stored_state_cannot_be_released : given.a_subscriber_over_protected_state
{
    ObserverSubscriberResult _result;

    void Establish()
    {
        FailTheKeyStore();
        _whenTheClientReduces = _protected.Recover;
    }

    async Task Because() => _result = await Deliver();

    [Fact] public void should_not_reduce() => _operations.ShouldBeEmpty();
    [Fact] public void should_keep_the_stored_values() => StoredFor(Partition).ShouldEqual(_storedBefore);
    [Fact] public void should_fail_the_partition() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] public void should_fail_for_the_unavailable_content() => _result.Kind.ShouldEqual(FailureKind.ProtectedContentUnavailable);
    [Fact] public void should_report_nothing_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] public void should_not_disclose_the_subject() => string.Join(' ', _result.ExceptionMessages.Append(_result.ExceptionStackTrace)).Contains(Partition).ShouldBeFalse();

    protected virtual void FailTheKeyStore() => _protected.FailAtTheFence();
}
