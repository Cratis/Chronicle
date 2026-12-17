// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_registering_a_rehearsal;

public class whose_merge_cleanup_is_pending : given.a_branch_catalog
{
    BranchDescriptor _merged;
    Exception? _error;

    async Task Establish()
    {
        await _catalog.RegisterRehearsal("Staging", true);
        _merged = await _catalog.RecordMerge(BranchScope.ForRehearsal("tenant-a", "Staging"), 2);
    }

    async Task Because() => _error = await Catch.Exception(() => _catalog.RegisterRehearsal("staging", false));

    [Fact] void should_refuse_to_register_the_rehearsal() => _error.ShouldBeOfExactType<RehearsalInUse>();
    [Fact] async Task should_keep_the_pending_removal() => (await _storage.Get(_merged.Name, _merged.Id)).ShouldEqual(_merged);
}
