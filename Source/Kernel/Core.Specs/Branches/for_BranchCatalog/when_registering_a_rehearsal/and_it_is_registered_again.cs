// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_registering_a_rehearsal;

public class and_it_is_registered_again : given.a_branch_catalog
{
    BranchDescriptor _first;
    BranchDescriptor _again;
    BranchDescriptor _changed;

    async Task Establish() => _first = await _catalog.RegisterRehearsal("Staging", false);

    async Task Because()
    {
        _again = await _catalog.RegisterRehearsal("staging", false);
        _changed = await _catalog.RegisterRehearsal("Staging", true);
    }

    [Fact] void should_return_the_same_rehearsal_whatever_the_case() => _again.ShouldEqual(_first);
    [Fact] void should_change_the_merge_setting() => _changed.AllowMerge.ShouldBeTrue();
    [Fact] void should_record_only_actual_changes() => _appended.ShouldContainOnly(new RehearsalRegistered("Staging", false), new RehearsalRegistered("Staging", true));
}
