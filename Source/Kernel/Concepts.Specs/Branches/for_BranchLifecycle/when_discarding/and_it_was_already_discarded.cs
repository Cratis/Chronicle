// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_discarding;

public class and_it_was_already_discarded : given.a_branch
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => BranchLifecycle.Discard(_branch with { Status = BranchStatus.Discarded }, Started.AddHours(1)));

    [Fact] void should_refuse_because_the_branch_has_ended() => _error.ShouldBeOfExactType<BranchIsNotOpen>();
}
