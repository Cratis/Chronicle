// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Branches;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Branches.for_Branches;

public class when_registering_a_rehearsal : given.a_branches_client
{
    RegisterRehearsalRequest _request;
    Exception _reserved;
    Exception _endingWithLineBreak;

    void Establish() => _branches.RegisterRehearsal(Arg.Do<RegisterRehearsalRequest>(request => _request = request), Arg.Any<CallContext>());

    async Task Because()
    {
        await _client.RegisterRehearsal("Staging", allowMerge: true);
        _reserved = await Catch.Exception(() => _client.RegisterRehearsal("Production"));
        _endingWithLineBreak = await Catch.Exception(() => _client.RegisterRehearsal("Staging\n"));
    }

    [Fact] void should_register_it_with_the_merge_setting() => (_request.Rehearsal, _request.AllowMerge).ShouldEqual(("Staging", true));
    [Fact] void should_refuse_a_reserved_name_before_reaching_the_kernel() => _reserved.ShouldBeOfExactType<InvalidRehearsalName>();
    [Fact] void should_refuse_a_name_ending_with_a_line_break() => _endingWithLineBreak.ShouldBeOfExactType<InvalidRehearsalName>();
}
