// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_changing_an_event_production_s_rehearsals_and_branches_see;

/// <summary>
/// Which of the events were redacted is not known, so every branch that might see one is rebuilt.
/// </summary>
public class and_every_event_of_a_subject_is_redacted : given.a_production_event_log_with_rehearsals_and_branches
{
    async Task Because() => await _eventSequence.Redact(_eventSourceId, RedactionReason.Unknown, [], CorrelationId.New(), [], Identity.System);

    [Fact] void should_have_the_rehearsal_change_its_copies() => _rehearsalLog.Received(1).MirrorOriginChanges(_eventSourceId, Arg.Is<IEnumerable<EventType>>(_ => _.SequenceEqual(new[] { _eventType })));
    [Fact] void should_replay_the_branch_forked_late() => ObserverIn("projection", _late).Received(1).RequestReplay();

    [Fact] void should_replay_the_branch_forked_early() => ObserverIn("projection", _early).Received(1).RequestReplay();
}
