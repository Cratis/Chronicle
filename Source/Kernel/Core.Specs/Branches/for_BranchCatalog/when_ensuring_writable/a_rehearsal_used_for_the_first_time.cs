// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_ensuring_writable;

public class a_rehearsal_used_for_the_first_time : given.a_branch_catalog
{
    BranchDescriptor _rehearsal;

    async Task Because() => _rehearsal = await _catalog.EnsureWritable(BranchScope.ForRehearsal("tenant-a", "Staging"));

    [Fact] void should_register_the_rehearsal() => _rehearsal.IsRehearsal.ShouldBeTrue();
    [Fact] void should_not_allow_merging_it() => _rehearsal.AllowMerge.ShouldBeFalse();
    [Fact] void should_record_the_registration() => _appended.ShouldContainOnly(new RehearsalRegistered("staging", false));
}
