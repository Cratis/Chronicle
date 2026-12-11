// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Branches;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Branches.for_Branches;

public class when_merging_a_rehearsal : given.a_branches_client
{
    MergeRehearsalRequest _request;

    void Establish() => _branches.MergeRehearsal(Arg.Do<MergeRehearsalRequest>(request => _request = request), Arg.Any<CallContext>());

    async Task Because() => await _client.MergeRehearsal("Staging");

    [Fact] void should_merge_the_rehearsal_in_the_connected_namespace() => (_request.EventStore, _request.Namespace, _request.Rehearsal).ShouldEqual((EventStore, Namespace, "Staging"));
    [Fact] void should_merge_every_event_when_none_are_selected() => _request.SequenceNumbers.ShouldBeEmpty();
}
