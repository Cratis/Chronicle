// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_renewing;

public class and_the_branch_was_purged_unobserved : given.a_branch_catalog
{
    Exception _error;
    BranchDescriptor? _branch;

    async Task Establish()
    {
        await StartSimulation();
        _appended.Clear();
        _clock.Now = _started.AddHours(20);
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _catalog.Renew("Simulation", "run-1"));
        _branch = await _storage.Get("Simulation", "run-1");
    }

    [Fact] void should_refuse_the_renewal() => _error.ShouldBeOfExactType<BranchIsNotOpen>();
    [Fact] void should_still_record_that_it_was_purged() => _branch!.Status.ShouldEqual(BranchStatus.Purged);
    [Fact] void should_record_the_transitions_it_went_through() => _appended.Count.ShouldEqual(3);
}
