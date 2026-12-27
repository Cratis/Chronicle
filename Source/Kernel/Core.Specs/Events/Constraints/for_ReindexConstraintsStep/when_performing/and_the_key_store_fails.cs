// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraintsStep.when_performing;

public class and_the_key_store_fails : for_ReindexConstraintsStep.given.a_reindex_step_with_protected_claims
{
    void Establish() => _failingManagers[SecondPerson] = _protection.ManagerWithUnreadableFence(new TimeoutException());

    async Task Because() => await Perform();

    [Fact] void should_fail_the_step() => _result.TryGetException(out _).ShouldBeTrue();
    [Fact] async Task should_report_progress_through_the_last_processed_event() => await _sequence.Received(1).ConstraintIndexRebuilt(_runId, Arg.Any<IEnumerable<ConstraintName>>(), new ConstraintIndexRebuildOutcome(true, 0UL));
    [Fact] void should_not_name_the_subject_in_the_failure() => FailureText().ShouldNotContain(SecondPerson);
    [Fact] void should_not_contain_the_value_in_the_failure() => FailureText().ShouldNotContain(SecondValue);

    string FailureText()
    {
        _result.TryGetException(out var error);
        return error!.ToString();
    }
}
