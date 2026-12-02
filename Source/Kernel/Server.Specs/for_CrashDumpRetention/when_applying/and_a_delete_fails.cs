// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public class and_a_delete_fails : given.a_dump_directory
{
    void Establish() => Directory.OnDelete = _ => throw new IOException();

    Task Because() => Retention.Prune(Settings(), 2, Logger);

    [Fact] void should_warn_and_continue_startup() => Logged(LogLevel.Warning).ShouldBeTrue();
}
