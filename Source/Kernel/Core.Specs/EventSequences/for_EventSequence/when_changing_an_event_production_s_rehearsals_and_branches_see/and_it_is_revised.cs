// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_changing_an_event_production_s_rehearsals_and_branches_see;

public class and_it_is_revised : given.a_production_event_log_with_rehearsals_and_branches
{
    async Task Because() => await _eventSequence.Revise(ChangedAt, _eventType, new JsonObject(), CorrelationId.New(), [], Identity.System);

    [Fact] void should_have_the_rehearsal_change_its_copies() => _rehearsalLog.Received(1).MirrorOriginChanges(_eventSourceId, Arg.Is<IEnumerable<EventType>>(_ => _.SequenceEqual(new[] { _eventType })));
    [Fact] void should_replay_the_branch_that_sees_the_event() => ObserverIn("projection", _late).Received(1).RequestReplay();
    [Fact] void should_not_replay_the_branch_that_forked_before_the_event() => ObserverIn("projection", _early).DidNotReceive().RequestReplay();
}
