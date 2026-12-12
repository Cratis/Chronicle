// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_ensuring_writable;

public class an_expired_branch : given.a_branch_catalog
{
    Exception _error;

    async Task Establish()
    {
        await StartSimulation();
        _clock.Now = _started + TimeSpan.FromHours(11);
    }

    async Task Because() => _error = await Catch.Exception(() => _catalog.EnsureWritable(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1")));

    [Fact] void should_refuse_writing() => _error.ShouldBeOfExactType<BranchIsReadOnly>();
}
