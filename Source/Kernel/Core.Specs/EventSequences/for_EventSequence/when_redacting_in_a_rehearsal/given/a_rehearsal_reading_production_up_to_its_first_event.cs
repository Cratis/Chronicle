// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSequences.Branches;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_redacting_in_a_rehearsal.given;

/// <summary>
/// The rehearsal Staging reads production's events 0 to 2 from production's event log, and appended its first event at 3.
/// </summary>
public class a_rehearsal_reading_production_up_to_its_first_event : for_EventSequence.given.an_event_sequence_in_a_live_rehearsal
{
    protected readonly List<(EventSequenceNumber SequenceNumber, IEnumerable<Causation> Causation)> _redacted = [];

    protected override IEventSequenceStorage CreateEventSequenceStorage() => Substitute.For<IBranchEventSequenceStorage>();

    protected override void DescribeHistory()
    {
        _production.AddRange([EventAt(0UL), EventAt(1UL), EventAt(2UL)]);
        _rehearsal.Add(EventAt(3UL, WatermarkedAt(2UL)));
    }

    void Establish()
    {
        ((IBranchEventSequenceStorage)_eventSequenceStorage).GetForkPoint().Returns(new EventSequenceNumber(2UL));
        _eventSequenceStorage.Redact(Arg.Any<EventSequenceNumber>(), Arg.Any<RedactionReason>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<IEnumerable<IdentityId>>(), Arg.Any<DateTimeOffset>())
            .Returns(call =>
            {
                _redacted.Add((call.ArgAt<EventSequenceNumber>(0), call.ArgAt<IEnumerable<Causation>>(3).ToArray()));
                return _rehearsal.Single(_ => _.Context.SequenceNumber == call.ArgAt<EventSequenceNumber>(0));
            });
    }
}
