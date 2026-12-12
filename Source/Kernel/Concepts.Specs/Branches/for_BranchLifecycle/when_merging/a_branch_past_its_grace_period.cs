// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_merging;

public class a_branch_past_its_grace_period : given.a_branch
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => BranchLifecycle.Merge(_branch, Started + TimeSpan.FromHours(16)));

    [Fact] void should_refuse_it() => _error.ShouldBeOfExactType<BranchIsNotOpen>();
}
