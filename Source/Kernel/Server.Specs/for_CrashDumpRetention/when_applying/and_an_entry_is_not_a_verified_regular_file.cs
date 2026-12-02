// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public class and_an_entry_is_not_a_verified_regular_file : given.a_dump_directory
{
    void Establish()
    {
        var disappearingReads = 0;
        var changingReads = 0;
        Directory.Entries.Remove(Dumps[^1].Name);
        Directory.Entries[Dumps[^2].Name] = () => disappearingReads++ == 0 ? Dumps[^2] : null;
        Directory.Entries[Dumps[^3].Name] = () => changingReads++ == 0 ? Dumps[^3] : Dumps[^3] with { Size = 101 };
    }

    Task Because() => Retention.Prune(Settings(), 1, Logger);

    [Fact] void should_not_delete_an_unverified_or_changed_entry() => Deleted().ShouldEqual(Dumps[1].Name);
}
