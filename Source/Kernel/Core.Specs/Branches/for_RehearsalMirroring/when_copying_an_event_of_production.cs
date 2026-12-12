// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Branches.for_RehearsalMirroring;

public class when_copying_an_event_of_production : Specification
{
    static readonly EventType _eventType = new("price-changed", EventTypeGeneration.First);
    static readonly Causation _root = new(DateTimeOffset.UnixEpoch, CausationType.Root, new Dictionary<string, string>());
    AppendedEvent _event;
    ExpandoObject _content;
    EventToAppendToStorage _copy;

    void Establish()
    {
        _content = new ExpandoObject();
        _event = new AppendedEvent(
            EventContext.From("store", "tenant-a", _eventType, EventSourceType.Default, "product-1", EventStreamType.All, EventStreamId.Default, 42UL, CorrelationId.New()) with
            {
                Causation = [_root],
                Hash = new EventHash("hash")
            },
            _content);
    }

    void Because() => _copy = RehearsalMirroring.ToAppend(_event, 7UL, [IdentityId.New()], new Dictionary<EventTypeGeneration, ExpandoObject> { [EventTypeGeneration.First] = _content }, DateTimeOffset.UnixEpoch);

    [Fact] void should_take_its_position_in_the_rehearsal() => _copy.SequenceNumber.ShouldEqual(new EventSequenceNumber(7UL));
    [Fact] void should_record_the_position_it_has_in_production() => BranchProvenance.MirroredFrom(_copy.Causation).ShouldEqual(new EventSequenceNumber(42UL));
    [Fact] void should_keep_the_causation_production_recorded() => _copy.Causation.ShouldContain(_root);
    [Fact] void should_keep_the_content_as_production_stored_it() => _copy.Content.ShouldBeSame(_content);
    [Fact] void should_keep_the_event_source() => _copy.EventSourceId.ShouldEqual((EventSourceId)"product-1");
    [Fact] void should_keep_the_hash() => _copy.ContentHashes[EventTypeGeneration.First].ShouldEqual(new EventHash("hash"));
}
