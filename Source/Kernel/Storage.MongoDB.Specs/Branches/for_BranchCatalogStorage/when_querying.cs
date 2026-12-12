// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Branches.for_BranchCatalogStorage;

[Collection(MongoDBCollection.Name)]
public class when_querying(MongoDBFixture fixture) : given.a_catalog_with_rehearsals_and_branches(fixture)
{
    BranchDescriptor? _rehearsalInAnotherCase;
    BranchDescriptor? _branch;
    BranchDescriptor? _missing;
    IEnumerable<BranchDescriptor> _openSimulations = default!;
    IEnumerable<BranchDescriptor> _open = default!;
    IEnumerable<BranchDescriptor> _all = default!;

    async Task Because()
    {
        _rehearsalInAnotherCase = await _storage.Get("STAGING", "staging");
        _branch = await _storage.Get("Simulation", "run-1");
        _missing = await _storage.Get("Simulation", "run-3");
        _openSimulations = await _storage.GetOpen("simulation");
        _open = await _storage.GetOpen();
        _all = await _storage.GetAll();
    }

    [Fact] void should_find_a_rehearsal_by_its_name_in_any_case() => _rehearsalInAnotherCase.ShouldEqual(_staging);
    [Fact] void should_read_back_a_branch_as_it_was_saved() => _branch.ShouldEqual(_firstSimulation);
    [Fact] void should_not_find_an_unknown_branch() => _missing.ShouldBeNull();
    [Fact] void should_only_return_open_branches_with_the_name() => _openSimulations.ShouldContainOnly(_firstSimulation);
    [Fact] void should_return_every_open_entry_including_expired_ones() => _open.ShouldContainOnly(_staging, _firstSimulation, _otherBranch);
    [Fact] void should_return_ended_entries_as_well_when_getting_all() => _all.ShouldContainOnly(_staging, _firstSimulation, _discardedSimulation, _otherBranch);
}
