// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Branches;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Branches.for_Branches.when_starting;

public class without_a_usable_lease : given.a_branches_client
{
    Exception _withoutLease;
    Exception _withoutGrace;

    async Task Because()
    {
        _withoutLease = await Catch.Exception(() => _client.Start("Simulation", "run-1", null!));
        _withoutGrace = await Catch.Exception(() => _client.Start("Simulation", "run-1", new BranchLease(TimeSpan.FromHours(1), TimeSpan.Zero)));
    }

    [Fact] void should_refuse_a_missing_lease() => _withoutLease.ShouldBeOfExactType<ArgumentNullException>();
    [Fact] void should_refuse_a_lease_without_grace() => _withoutGrace.ShouldBeOfExactType<InvalidBranchLease>();
    [Fact] void should_not_reach_the_kernel() => _branches.DidNotReceive().StartBranch(Arg.Any<StartBranchRequest>(), Arg.Any<CallContext>());
}
