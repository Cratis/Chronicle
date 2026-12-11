// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_renewing;

public class and_the_branch_expired : given.a_branch_catalog
{
    BranchDescriptor _branch;

    async Task Establish()
    {
        await StartSimulation();
        _appended.Clear();
        _clock.Now = _started.AddHours(12);
    }

    async Task Because() => _branch = await _catalog.Renew("Simulation", "run-1");

    [Fact] void should_be_active_again() => _branch.Status.ShouldEqual(BranchStatus.Active);

    [Fact]
    void should_record_the_expiry_before_the_renewal() => _appended.ShouldEqualInOrder(
    [
        new BranchExpiring("Simulation", "run-1", _started.AddHours(10)),
        new BranchExpired("Simulation", "run-1", _started.AddHours(15)),
        new BranchRenewed("Simulation", "run-1", _started.AddHours(22))
    ]);
}
