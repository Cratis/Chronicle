// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_resolving_the_destination;

public class and_the_resolution_fails : given.an_event_sequence
{
    readonly List<Exception> _errors = [];
    protected override EventSequenceId SequenceId => "orders";

    protected override void ConfigureSequenceName() => _reservedEventSequenceIds
        .WellKnownDestinationOf(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EventSequenceId>())
        .Returns(Task.FromException<EventSequenceId?>(new IOException("The database is unavailable.")));

    async Task Because()
    {
        _errors.Add(await Catch.Exception(() => AppendAnEvent()));
        _errors.Add(await Catch.Exception(() => AppendAnEvent()));
    }

    [Fact] void should_refuse_every_attempt() => _errors.ShouldEachConformTo(error => error is ReservedEventSequenceName);
    [Fact] void should_ask_again_on_the_next_attempt() => _reservedEventSequenceIds.Received(2).WellKnownDestinationOf(EventStore, EventStoreNamespace, SequenceId);
    [Fact] void should_not_append() => _appendedSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_not_write_state() => StateWrites.ShouldEqual(0);
    [Fact] void should_not_create_indexes() => _eventSequenceStorage.DidNotReceive().EnsureIndexes();
}
