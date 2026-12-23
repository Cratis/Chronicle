// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_an_idempotency_key;

public class and_the_commit_result_is_unknown_and_another_key_holds_the_slot : given.a_keyed_append_with_an_unknown_outcome
{
    void Establish() => _storedInSlot = own => own with { Id = "other" };

    async Task Because() => _result = await AppendKeyed();

    [Fact] void should_not_succeed() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_report_an_unknown_outcome() => _result.Result.Errors.ShouldContain(AppendError.AppendOutcomeUnknown);
    [Fact] async Task should_not_deliver_the_other_event_as_its_own() => await _appendedEventsQueues.DidNotReceive().Enqueue(Arg.Any<IEnumerable<AppendedEvent>>());
}
