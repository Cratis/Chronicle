// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Branches;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Branches.for_Branches.when_starting;

public class a_branch_of_main : given.a_branches_client
{
    IBranch _branch;
    StartBranchRequest _request;

    void Establish() => _branches.StartBranch(Arg.Do<StartBranchRequest>(request => _request = request), Arg.Any<CallContext>());

    async Task Because() => _branch = await _client.Start("Simulation", "run-1", new BranchLease(TimeSpan.FromHours(10), TimeSpan.FromHours(5)), ["what-if"]);

    [Fact] void should_start_it_from_main() => _request.Origin.ShouldEqual("Main");
    [Fact] void should_send_the_lease() => (_request.LeaseDuration, _request.GracePeriod).ShouldEqual((TimeSpan.FromHours(10), TimeSpan.FromHours(5)));
    [Fact] void should_start_it_in_the_connected_namespace() => (_request.EventStore, _request.Namespace).ShouldEqual((EventStore, Namespace));
    [Fact] void should_return_the_branch_as_the_kernel_describes_it() => (_branch.ForkPoint.Value, _branch.Status, _branch.LeaseExpires).ShouldEqual((41UL, BranchStatus.Active, _started.AddHours(10)));
}
