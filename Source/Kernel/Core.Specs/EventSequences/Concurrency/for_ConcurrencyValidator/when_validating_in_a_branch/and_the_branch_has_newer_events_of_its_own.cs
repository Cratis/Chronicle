// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.Concurrency.for_ConcurrencyValidator.when_validating_in_a_branch;

public class and_the_branch_has_newer_events_of_its_own : given.a_concurrency_validator_of_a_branch
{
    Option<ConcurrencyViolation> _result;

    void Establish() => _branchStorage.GetTailSequenceNumber(
        Arg.Any<IEnumerable<EventType>?>(),
        _eventSourceId,
        Arg.Any<EventSourceType?>(),
        Arg.Any<EventStreamId?>(),
        Arg.Any<EventStreamType?>()).Returns(43UL);

    async Task Because() => _result = await _validator.Validate(_eventSourceId, ExpectingAt(42UL));

    [Fact] void should_report_a_violation_against_its_own_tail() => _result.GetValue().ActualSequenceNumber.Value.ShouldEqual(43UL);
    [Fact] void should_not_look_at_the_origin() => _originStorage.DidNotReceiveWithAnyArgs().GetTailSequenceNumber(default, default, default, default, default);
}
