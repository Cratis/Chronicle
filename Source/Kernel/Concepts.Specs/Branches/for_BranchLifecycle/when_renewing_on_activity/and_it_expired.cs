// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_renewing_on_activity;

public class and_it_expired : given.a_branch
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => BranchLifecycle.RenewOnActivity(_branch, Started + TimeSpan.FromHours(11)));

    [Fact] void should_refuse_the_activity() => _error.ShouldBeOfExactType<BranchIsReadOnly>();
}
