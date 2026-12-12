// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_starting;

public class a_branch_from_another_branch : given.a_branch_catalog
{
    Exception _error;

    async Task Establish() => await StartSimulation();

    async Task Because() => _error = await Catch.Exception(() => _catalog.Start("Forecast", "run-1", "Simulation", [], new(TimeSpan.FromHours(1), TimeSpan.FromHours(1))));

    [Fact] void should_refuse_a_branch_on_a_branch() => _error.ShouldBeOfExactType<BranchOnBranchNotAllowed>();
}
