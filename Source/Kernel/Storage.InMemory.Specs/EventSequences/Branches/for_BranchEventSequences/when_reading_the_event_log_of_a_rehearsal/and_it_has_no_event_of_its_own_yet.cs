// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.Branches.for_BranchEventSequences.when_reading_the_event_log_of_a_rehearsal;

public class and_it_has_no_event_of_its_own_yet : given.production_and_a_rehearsal
{
    IReadOnlyList<AppendedEvent> _events;

    async Task Because() => _events = await ReadAll(await _eventLog.GetFromSequenceNumber(EventSequenceNumber.First));

    [Fact] void should_read_nothing() => _events.ShouldBeEmpty();
}
