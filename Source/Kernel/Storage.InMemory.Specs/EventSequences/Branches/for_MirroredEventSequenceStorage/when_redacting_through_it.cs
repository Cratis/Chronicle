// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSequences.Branches;
using Cratis.Chronicle.Storage.Identities;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.Branches.for_MirroredEventSequenceStorage;

/// <summary>
/// A rehearsal reads production's event log through a read-only view: a redaction made there would change production.
/// </summary>
public class when_redacting_through_it : Specification
{
    static readonly EventType _placed = new("placed", EventTypeGeneration.First);
    EventSequenceStorage _production;
    MirroredEventSequenceStorage _mirrored;
    Exception _error;
    AppendedEvent _productionEventAfterwards;

    async Task Establish()
    {
        var identities = Substitute.For<IIdentityStorage>();
        identities.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);
        _production = new("store", "tenant-a", EventSequenceId.Log, identities);
        _mirrored = new(_production);
        await _production.AppendMany([new EventToAppendToStorage(0UL, EventSourceType.Default, "a", EventStreamType.All, EventStreamId.Default, _placed, CorrelationId.New(), [], [], [], DateTimeOffset.UtcNow, new ExpandoObject(), EventHash.NotSet, new Subject("a"))]);
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _mirrored.Redact(0UL, RedactionReason.Unknown, CorrelationId.New(), [], [], DateTimeOffset.UnixEpoch));
        _productionEventAfterwards = await _production.GetEventAt(0UL);
    }

    [Fact] void should_refuse() => _error.ShouldBeOfExactType<ProductionEventLogIsReadOnly>();
    [Fact] void should_leave_production_s_event_unchanged() => _productionEventAfterwards.Context.EventType.Id.ShouldEqual(_placed.Id);
}
