// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_an_idempotency_key;

public class and_the_commit_result_is_unknown_and_it_was_stored : given.a_keyed_append_with_an_unknown_outcome
{
    async Task Because() => _result = await AppendKeyed();

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_the_slot_it_was_stored_in() => _result.Result.SequenceNumber.ShouldEqual(EventSequenceNumber.First);
}
