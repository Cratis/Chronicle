// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences.for_ReplicaSetMongoDBFixture.when_running_startup_command.given;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_ReplicaSetMongoDBFixture.when_running_startup_command;

public class and_mongod_exits_before_it_is_ready : Specification
{
    int _exitCode;
    string _stderr;

    async Task Because() => (_exitCode, _stderr) = await a_startup_command.Run(
        "mongod() { echo 'simulated mongod error' >&2; return 14; }; mongosh() { return 1; }; ");

    [Fact] void should_exit_with_a_failure() => _exitCode.ShouldEqual(1);
    [Fact] void should_say_that_mongod_exited() => _stderr.ShouldContain("mongod exited before it was ready");
    [Fact] void should_retain_the_mongod_output() => _stderr.ShouldContain("simulated mongod error");
}
