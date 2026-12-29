// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences.Idempotency;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_an_idempotency_key;

public class and_the_commit_result_is_unknown_and_the_key_was_used_for_another_stream : given.a_keyed_append_with_an_unknown_outcome
{
    void Establish()
    {
        var winner = AppendFingerprint.Compute(Input(_request with { eventStreamId = "another-stream" }), []).GetResult().Format();
        _storedInSlot = own => own with { Fingerprint = winner };
    }

    async Task Because() => _result = await AppendKeyed();

    [Fact] void should_not_succeed() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_report_the_key_as_used_for_other_content() => _result.Conflicts.Single().Reason.ShouldEqual(IdempotencyConflictReason.Content);
    [Fact] async Task should_not_deliver_the_other_event_as_its_own() => await _appendedEventsQueues.DidNotReceive().Enqueue(Arg.Any<IEnumerable<AppendedEvent>>());
}
