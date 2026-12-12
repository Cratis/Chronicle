// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle;

public class when_ensuring_it_is_writable : given.a_branch
{
    [Fact] void should_allow_writes_while_expiring() => Catch.Exception(() => BranchLifecycle.EnsureWritable(_branch, Started.AddHours(9))).ShouldBeNull();
    [Fact] void should_make_an_expired_branch_read_only() => Catch.Exception(() => BranchLifecycle.EnsureWritable(_branch, Started.AddHours(11))).ShouldBeOfExactType<BranchIsReadOnly>();
}
