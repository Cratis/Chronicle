// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

public class a_publication_with_an_unknown_append_outcome : appending_many_events
{
    protected static readonly EventPublication _own = new("own", "fingerprint");
    protected static readonly EventPublication _other = new("other", "fingerprint");

    protected Storage.InMemory.EventSequences.EventSequenceStorage _log;
    protected EventPublication _storedInSlot;
    protected AppendResult _result;

    protected override async Task<EventSequence> CreateEventSequence()
    {
        _eventSequenceStorage = Substitute.For<IEventSequenceStorage, IEventPublicationStorage>();
        _namespaceStorage.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(_eventSequenceStorage);
        _log = new(EventStore, EventStoreNamespace, SequenceId, _identityStorage);
        _eventHashCalculator.Calculate(Arg.Any<EventTypeId>(), Arg.Any<EventSourceId>(), Arg.Any<ExpandoObject>()).Returns((EventHash)"submitted-hash");
        _eventSequenceStorage.GetEventAt(Arg.Any<EventSequenceNumber>()).Returns(call => _log.GetEventAt(call.Arg<EventSequenceNumber>()));
        _eventSequenceStorage.GetTailSequenceNumber().Returns(_ => _log.GetTailSequenceNumber());
        _eventSequenceStorage.ReadBackAppend(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<CancellationToken>())
            .Returns(call => _log.ReadBackAppend(call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventSequenceNumber>(1), call.ArgAt<CancellationToken>(2)));

        var publications = (IEventPublicationStorage)_eventSequenceStorage;
        publications.TryGetPublication(Arg.Any<EventPublication>()).Returns(call => _log.TryGetPublication(call.Arg<EventPublication>()));
        publications.TryGetPublications(Arg.Any<IEnumerable<string>>()).Returns(call => _log.TryGetPublications(call.Arg<IEnumerable<string>>()));
        publications.AppendPublication(Arg.Any<EventPublication>(), Arg.Any<EventToAppendToStorage>())
            .Returns(call => StoreAndLoseTheOutcome(call.Arg<EventToAppendToStorage>()));
        return await base.CreateEventSequence();
    }

    protected Task<AppendResult> Publish() => _eventSequence.AppendPublication(
        _own.Id,
        _own.Fingerprint,
        EventToAppendFor(_eventSourceId),
        CorrelationId.New(),
        [],
        Identity.System);

    async Task<Result<EventPublicationReceipt, DuplicateEventSequenceNumber>> StoreAndLoseTheOutcome(EventToAppendToStorage @event)
    {
        await _log.AppendPublication(_storedInSlot, @event);
        throw new SimulatedStorageError();
    }
}
