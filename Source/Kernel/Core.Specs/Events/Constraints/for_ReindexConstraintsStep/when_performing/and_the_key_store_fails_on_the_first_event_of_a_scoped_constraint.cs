// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraintsStep.when_performing;

public class and_the_key_store_fails_on_the_first_event_of_a_scoped_constraint : for_ReindexConstraintsStep.given.a_reindex_step_with_protected_claims
{
    void Establish()
    {
        ScopeTheUniqueConstraint();
        _failingManagers[FirstPerson] = _protection.ManagerWithUnreadableFence(new TimeoutException());
    }

    async Task Because() => await Perform();

    [Fact] void should_fail_the_step() => _result.TryGetException(out _).ShouldBeTrue();
    [Fact] async Task should_not_hand_over_the_rebuild() => await _sequence.DidNotReceive().ConstraintIndexRebuilt(Arg.Any<ConstraintIndexRebuildRunId>(), Arg.Any<IEnumerable<ConstraintName>>(), Arg.Any<ConstraintIndexRebuildOutcome>());
}
