// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_a_conflict_then_a_commit : given.a_service_with_an_enforced_caller
{
    List<ConcurrencyScopes> _scopes;

    void Establish()
    {
        _scopes = [];
        var storageSequence = _storage.GetEventStore(default!).GetNamespace(default!).GetEventSequence(default!);
        storageSequence.GetTailSequenceNumber(Arg.Any<IEnumerable<Concepts.Events.EventType>?>(), Arg.Any<Concepts.Events.EventSourceId?>()).Returns(Task.FromResult((EventSequenceNumber)3), Task.FromResult((EventSequenceNumber)4));

        var calls = 0;
        _eventSequence
            .AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Do<ConcurrencyScopes>(scopes => _scopes.Add(scopes)))
            .Returns(_ => ++calls == 1
                ? new AppendManyResult { ConcurrencyCheckPerformed = true, ConcurrencyViolations = [new ConcurrencyViolation("subscription", 3, 4)] }
                : new AppendManyResult { ConcurrencyCheckPerformed = true });
    }

    async Task Because() => await _service.Add(_request);

    [Fact] void should_append_twice() => _scopes.Count.ShouldEqual(2);

    [Fact] void should_re_sign_against_the_new_predecessor() =>
        _scopes.Select(_ => _.Scopes["subscription"].SequenceNumber).ShouldContainOnly((EventSequenceNumber)3, (EventSequenceNumber)4);
}
