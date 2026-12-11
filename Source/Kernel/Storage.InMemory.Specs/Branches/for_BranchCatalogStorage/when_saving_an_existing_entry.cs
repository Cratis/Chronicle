// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.InMemory.Branches.for_BranchCatalogStorage;

public class when_saving_an_existing_entry : given.a_catalog_with_rehearsals_and_branches
{
    BranchDescriptor _renewed;
    IEnumerable<BranchDescriptor> _all;

    async Task Because()
    {
        _renewed = BranchLifecycle.Renew(_firstSimulation, _now.AddMinutes(30)).Branch;
        await _storage.Save(_renewed);
        _all = await _storage.GetAll();
    }

    [Fact] void should_replace_it_rather_than_add_another() => _all.Count(entry => entry.Id == _firstSimulation.Id && entry.Name == _firstSimulation.Name).ShouldEqual(1);
    [Fact] void should_keep_the_new_lease() => _all.Single(entry => entry.Id == _firstSimulation.Id && entry.Name == _firstSimulation.Name).LeaseExpires.ShouldEqual(_now.AddMinutes(90));
}
