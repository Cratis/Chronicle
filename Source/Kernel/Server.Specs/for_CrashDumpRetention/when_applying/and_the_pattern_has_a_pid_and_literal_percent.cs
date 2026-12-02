// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public class and_the_pattern_has_a_pid_and_literal_percent : given.a_dump_directory
{
    void Establish()
    {
        string[] names = ["core%.10", "core%.11", "core%.abc", "core.12", "core%.11.partial", "core%.11.PARTIAL"];
        Directory.Names = names;
        foreach (var (name, index) in names.Select((name, index) => (name, index)))
        {
            Directory.Entries[name] = () => new CrashDumpFile(name, NewestWrite.AddSeconds(index), 100, (ulong)index);
        }
    }

    Task Because() => Retention.Prune(Settings("/dumps/core%%.%p"), 1, Logger);

    [Fact] void should_only_delete_an_older_dump_with_the_literal_percent_and_a_numeric_pid() =>
        Deleted().ShouldEqual("core%.10");
}
