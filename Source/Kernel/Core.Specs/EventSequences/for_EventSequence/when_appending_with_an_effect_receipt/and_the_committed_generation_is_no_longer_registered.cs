// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Storage.EventTypes;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_an_effect_receipt;

public class and_the_committed_generation_is_no_longer_registered : given.an_event_sequence_with_effect_receipts
{
    async Task Establish()
    {
        _commitThenFail = true;
        var schema = await _eventTypesStorage.GetFor(_eventType.Id, _eventType.Generation);
        var missing = new MissingEventSchemaForEventType(EventStore, _eventType.Id, _eventType.Generation);
        _eventTypesStorage.Configure().GetFor(_eventType.Id, _eventType.Generation)
            .Returns(_ => _durableStorage.Events.Count == 0 ? Task.FromResult(schema) : Task.FromException<EventTypeSchema>(missing));
    }

    async Task Because() => _result = await AppendEffect();

    [Fact] void should_repair_the_constraint_index_for_the_committed_event() => _constraintIndexSequenceNumbers.ShouldContainOnly(EventSequenceNumber.First);
}
