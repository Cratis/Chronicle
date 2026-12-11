// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Branches;
using Cratis.Chronicle.Events;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Branches.for_Branches;

public class when_merging_a_branch : given.a_branches_client
{
    MergeBranchRequest _request;
    IBranch _merged;

    void Establish() => _branches.MergeBranch(Arg.Do<MergeBranchRequest>(request => _request = request), Arg.Any<CallContext>());

    async Task Because()
    {
        var branch = await _client.Get("Simulation", "run-1");
        _stored.Status = Contracts.Branches.BranchStatus.Merged;
        _merged = await branch!.Merge([new EventSequenceNumber(42), new EventSequenceNumber(44)]);
    }

    [Fact] void should_merge_the_branch_by_name_and_id() => (_request.Name, _request.Id).ShouldEqual(("Simulation", "run-1"));
    [Fact] void should_send_the_selection() => _request.SequenceNumbers.ShouldContainOnly(42UL, 44UL);
    [Fact] void should_return_the_merged_branch() => _merged.Status.ShouldEqual(BranchStatus.Merged);
}
