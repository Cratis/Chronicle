// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_repairing_after_a_content_change;

public class and_one_observer_fails : given.a_production_event_log_with_rehearsals_and_branches
{
    readonly Exception _failure = new InvalidOperationException("The observer could not be asked");

    void Establish() => ObserverIn("reducer", null).ReplayPartition(Arg.Any<Key>()).Returns(Task.FromException(_failure));

    public static TheoryData<string> Changes => ["redaction", "redaction of a subject", "revision"];

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task should_still_ask_the_rest_and_throw_the_failure_unchanged(string change)
    {
        var error = await Catch.Exception(() => Make(change));

        error.ShouldEqual(_failure);
        await ObserverIn("reactor", null).Received(1).ReplayPartition((Key)_eventSourceId);
        await _rehearsalLog.Received(1).MirrorOriginChanges(_eventSourceId, Arg.Any<IEnumerable<EventType>>());
        await ObserverIn("projection", _late).Received(1).Replay();
    }

    Task Make(string change) => change switch
    {
        "redaction" => _eventSequence.Redact(ChangedAt, RedactionReason.Unknown, CorrelationId.New(), [], Identity.System),
        "redaction of a subject" => _eventSequence.Redact(_eventSourceId, RedactionReason.Unknown, [], CorrelationId.New(), [], Identity.System),
        _ => _eventSequence.Revise(ChangedAt, _eventType, new JsonObject(), CorrelationId.New(), [], Identity.System)
    };
}
