// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_enforcement_and_an_identified_caller : given.a_service_with_an_enforced_caller
{
    EventStoreSubscriptionAdded _registration;
    ConcurrencyScopes _scopes;

    async Task Because()
    {
        await _service.Add(_request);
        _registration = AppendedRegistration();
        _scopes = (ConcurrencyScopes)_eventSequence.ReceivedCalls().Single(call => call.GetMethodInfo().Name == nameof(IEventSequence.AppendMany)).GetArguments()[4]!;
    }

    [Fact] async Task should_publish_the_proven_owner() =>
        (await _committed.Store.Get("subscription"))!.Creator.ShouldEqual(new EventStoreSubscriptionCreator(_caller.Issuer, _caller.Subject, _caller.IsClient));

    [Fact] void should_record_the_authenticated_caller_as_creator() => _registration.Creator.ShouldEqual(_caller);

    [Fact] void should_sign_the_registration_for_its_slot() =>
        _proof.Verify(
            "target-event-store",
            Concepts.EventStoreNamespaceName.Default,
            EventSequenceId.System,
            typeof(EventStoreSubscriptionAdded).GetEventType(),
            "subscription",
            _tail,
            EventStoreSubscriptionProvenance.Body("subscription", _registration),
            _registration.Proof).ShouldBeTrue();

    [Fact] void should_guard_the_append_with_the_committed_predecessor() =>
        _scopes.Scopes["subscription"].SequenceNumber.ShouldEqual(_tail);

    [Fact] void should_not_append_without_the_proof() =>
        _eventSequence.DidNotReceiveWithAnyArgs().Append(default!, default!);
}
