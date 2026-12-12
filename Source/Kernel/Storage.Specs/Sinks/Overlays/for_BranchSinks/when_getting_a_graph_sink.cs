// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_BranchSinks;

public class when_getting_a_graph_sink : given.branch_sinks
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => SinksFor(BranchScope.ForRehearsal("tenant-a", "Staging")).GetGraphFor(_orders));

    [Fact] void should_refuse_it() => _error.ShouldBeOfExactType<GraphSinksAreNotBranched>();
}
