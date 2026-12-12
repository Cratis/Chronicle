// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Branches;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Branches.for_Branches;

public class when_renewing_a_branch : given.a_branches_client
{
    RenewBranchRequest _request;
    IBranch _renewed;

    void Establish() => _branches.RenewBranch(Arg.Do<RenewBranchRequest>(request => _request = request), Arg.Any<CallContext>());

    async Task Because()
    {
        var branch = await _client.Get("Simulation", "run-1");
        _stored.LeaseExpires = _started.AddHours(20);
        _renewed = await branch!.Renew();
    }

    [Fact] void should_renew_the_branch_by_name_and_id() => (_request.Name, _request.Id).ShouldEqual(("Simulation", "run-1"));
    [Fact] void should_return_the_renewed_lease() => _renewed.LeaseExpires.ShouldEqual(_started.AddHours(20));
}
