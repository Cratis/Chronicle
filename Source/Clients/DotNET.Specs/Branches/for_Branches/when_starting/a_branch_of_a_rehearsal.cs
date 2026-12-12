// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Branches;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Branches.for_Branches.when_starting;

public class a_branch_of_a_rehearsal : given.a_branches_client
{
    StartBranchRequest _request;

    void Establish() => _branches.StartBranch(Arg.Do<StartBranchRequest>(request => _request = request), Arg.Any<CallContext>());

    async Task Because() => await _client.Start("Simulation", "run-1", new RehearsalName("Staging"), new BranchLease(TimeSpan.FromHours(10), TimeSpan.FromHours(5)));

    [Fact] void should_start_it_from_the_rehearsal() => _request.Origin.ShouldEqual("Staging");
}
