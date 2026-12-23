// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_ReplicaSetMongoDBFixture.when_running_startup_command.given;

public static class a_failed_initiation_command
{
    public static Task<(int ExitCode, string Stderr)> Run() => a_startup_command.Run(
        "mongod() { :; }; mongosh() { if [ \"$1\" = \"--quiet\" ]; then return 0; fi; echo 'simulated initiation error' >&2; return 23; }; ");
}
