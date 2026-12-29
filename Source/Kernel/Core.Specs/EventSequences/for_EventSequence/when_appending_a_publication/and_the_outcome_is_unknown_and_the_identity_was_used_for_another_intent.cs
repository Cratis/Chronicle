// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_a_publication;

public class and_the_outcome_is_unknown_and_the_identity_was_used_for_another_intent : given.a_publication_with_an_unknown_append_outcome
{
    void Establish() => _storedInSlot = _own with { Fingerprint = "another-fingerprint" };

    async Task Because() => _result = await Publish();

    [Fact] void should_not_succeed() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_report_an_unknown_outcome() => _result.Errors.ShouldContainOnly(AppendError.AppendOutcomeUnknown);
    [Fact] async Task should_not_deliver_the_other_publication_as_its_own() => await _appendedEventsQueues.DidNotReceive().Enqueue(Arg.Any<IEnumerable<AppendedEvent>>());
}
