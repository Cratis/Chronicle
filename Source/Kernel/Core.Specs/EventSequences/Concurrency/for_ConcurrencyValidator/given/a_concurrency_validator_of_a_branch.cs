// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.EventSequences.Concurrency.for_ConcurrencyValidator.given;

public class a_concurrency_validator_of_a_branch : Specification
{
    protected static readonly EventSequenceNumber _forkPoint = 41UL;
    protected ConcurrencyValidator _validator;
    protected IEventSequenceStorage _branchStorage;
    protected IEventSequenceStorage _originStorage;
    protected EventSourceId _eventSourceId;

    void Establish()
    {
        _eventSourceId = "order-1";
        _branchStorage = Substitute.For<IEventSequenceStorage>();
        _originStorage = Substitute.For<IEventSequenceStorage>();
        _branchStorage.GetTailSequenceNumber(
            Arg.Any<IEnumerable<EventType>?>(),
            Arg.Any<EventSourceId?>(),
            Arg.Any<EventSourceType?>(),
            Arg.Any<EventStreamId?>(),
            Arg.Any<EventStreamType?>()).Returns(EventSequenceNumber.Unavailable);
        _validator = new ConcurrencyValidator(
            _branchStorage,
            NullLogger<ConcurrencyValidator>.Instance,
            new EventSequenceMutationEpoch(0),
            new ConcurrencyOrigin(_originStorage, _forkPoint));
    }

    protected static ConcurrencyScope ExpectingAt(EventSequenceNumber sequenceNumber) => new(sequenceNumber, true, null, null, null, null);

    protected void OriginTailIs(EventSequenceNumber tail, params ulong[] eventsFromTheStart)
    {
        _originStorage.GetTailSequenceNumber(
            Arg.Any<IEnumerable<EventType>?>(),
            _eventSourceId,
            Arg.Any<EventSourceType?>(),
            Arg.Any<EventStreamId?>(),
            Arg.Any<EventStreamType?>()).Returns(tail);

        var cursor = Substitute.For<IEventCursor>();
        cursor.MoveNext().Returns(true, false);
        cursor.Current.Returns(eventsFromTheStart.Select(sequenceNumber => new AppendedEvent(
            EventContext.From("store", "tenant-a", new EventType("order-placed", EventTypeGeneration.First), EventSourceType.Default, _eventSourceId, EventStreamType.All, EventStreamId.Default, sequenceNumber, CorrelationId.NotSet),
            new ExpandoObject())).ToArray());
        _originStorage.GetFromSequenceNumber(
            EventSequenceNumber.First,
            _eventSourceId,
            Arg.Any<EventSourceType?>(),
            Arg.Any<EventStreamType?>(),
            Arg.Any<EventStreamId?>(),
            Arg.Any<IEnumerable<EventType>?>()).Returns(cursor);
    }
}
