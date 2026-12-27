// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraintsStep.when_performing;

public class and_the_key_store_fails_after_a_closing_event : for_ReindexConstraintsStep.given.a_reindex_step_with_protected_claims
{
    void Establish()
    {
        ScopeTheUniqueConstraint();
        _definitions.Add(_closing);
        _state.Changes = [.. _state.Changes, new(_closing.Name, true, [ConstraintChangeType.EventAdded])];
        var claim = _events[0];
        _events.Clear();
        _events.Add(Event("Closed", 0, Payload("period", "january")));
        _events.Add(claim with { Context = claim.Context with { SequenceNumber = 1 } });
        _failingManagers[FirstPerson] = _protection.ManagerWithUnreadableFence(new TimeoutException());
    }

    async Task Because() => await Perform();

    [Fact] void should_fail_the_step() => _result.TryGetException(out _).ShouldBeTrue();
    [Fact] async Task should_not_hand_over_the_rebuild() => await _sequence.DidNotReceive().ConstraintIndexRebuilt(Arg.Any<ConstraintIndexRebuildRunId>(), Arg.Any<IEnumerable<ConstraintName>>(), Arg.Any<ConstraintIndexRebuildOutcome>());
}
