// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_redacting_in_a_rehearsal;

public class an_event_it_reads_from_production : given.a_rehearsal_reading_production_up_to_its_first_event
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _eventSequence.Redact(1UL, RedactionReason.Unknown, CorrelationId.New(), [], Identity.System));

    [Fact] void should_refuse_changing_production_s_event() => _error.ShouldBeOfExactType<EventIsHeldByOrigin>();
    [Fact] void should_redact_nothing() => _redacted.ShouldBeEmpty();
}
