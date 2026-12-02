// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public class and_a_partial_write_appears_during_the_scan : given.a_dump_directory
{
    const string PartialName = "core.12.partial";

    void Establish()
    {
        Directory.Names = Enumerate();
        Directory.Entries["core.13.partial"] = () => new CrashDumpFile("core.13.partial", NewestWrite, 100, 101);
        Directory.Entries[PartialName] = () => new CrashDumpFile(PartialName, NewestWrite.AddMinutes(-9), 100, 100);
    }

    Task Because() => Retention.Prune(Settings("/dumps/core.%t.partial"), 1, Logger);

    [Fact] void should_never_delete_a_partial_write_even_if_the_name_matches_the_pattern() => Deleted().ShouldBeEmpty();

    static IEnumerable<string> Enumerate()
    {
        yield return "core.13.partial";
        yield return PartialName;
    }
}
