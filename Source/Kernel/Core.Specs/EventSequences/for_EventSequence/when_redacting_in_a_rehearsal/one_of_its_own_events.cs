// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_redacting_in_a_rehearsal;

public class one_of_its_own_events : given.a_rehearsal_reading_production_up_to_its_first_event
{
    async Task Because() => await _eventSequence.Redact(3UL, RedactionReason.Unknown, CorrelationId.New(), [], Identity.System);

    [Fact] void should_redact_it() => _redacted.Select(_ => _.SequenceNumber).ShouldEqual([new EventSequenceNumber(3UL)]);
    [Fact] void should_keep_its_watermark() => BranchProvenance.WatermarkOf(_redacted[0].Causation).ShouldEqual(new EventSequenceNumber(2UL));
}
