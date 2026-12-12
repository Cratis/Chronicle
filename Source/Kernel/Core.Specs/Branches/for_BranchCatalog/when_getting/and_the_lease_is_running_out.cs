// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_getting;

public class and_the_lease_is_running_out : given.a_branch_catalog
{
    BranchDescriptor? _branch;

    async Task Establish()
    {
        await StartSimulation();
        _appended.Clear();
        _clock.Now = _started.AddHours(9);
    }

    async Task Because() => _branch = await _catalog.Get("Simulation", "run-1");

    [Fact] void should_be_expiring() => _branch!.Status.ShouldEqual(BranchStatus.Expiring);
    [Fact] void should_warn_once() => _appended.ShouldContainOnly(new BranchExpiring("Simulation", "run-1", _started.AddHours(10)));
}
