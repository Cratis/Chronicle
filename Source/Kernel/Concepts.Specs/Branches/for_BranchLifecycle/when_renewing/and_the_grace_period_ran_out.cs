// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_renewing;

public class and_the_grace_period_ran_out : given.a_branch
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => BranchLifecycle.Renew(_branch, Started.AddHours(15)));

    [Fact] void should_refuse_because_the_branch_has_ended() => _error.ShouldBeOfExactType<BranchIsNotOpen>();
}
