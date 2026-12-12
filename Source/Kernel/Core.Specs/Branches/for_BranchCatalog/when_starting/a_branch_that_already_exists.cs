// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_starting;

public class a_branch_that_already_exists : given.a_branch_catalog
{
    Exception _error;

    async Task Establish() => await StartSimulation();

    async Task Because() => _error = await Catch.Exception(() => StartSimulation());

    [Fact] void should_refuse_it() => _error.ShouldBeOfExactType<BranchAlreadyExists>();
    [Fact] void should_only_record_the_first_start() => _appended.Count.ShouldEqual(1);
}
