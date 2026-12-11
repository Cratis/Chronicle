// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_ensuring_writable;

public class a_registered_rehearsal : given.a_branch_catalog
{
    BranchDescriptor _registered;
    BranchDescriptor _rehearsal;

    async Task Establish()
    {
        _registered = await _catalog.RegisterRehearsal("Staging", true);
        _appended.Clear();
    }

    async Task Because() => _rehearsal = await _catalog.EnsureWritable(BranchScope.ForRehearsal("tenant-a", "Staging"));

    [Fact] void should_return_the_registered_rehearsal() => _rehearsal.ShouldEqual(_registered);
    [Fact] void should_record_nothing() => _appended.ShouldBeEmpty();
}
