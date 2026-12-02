// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public class and_matching_dumps_are_found_before_the_entry_limit : given.a_dump_directory
{
    [Theory]
    [InlineData(1000, 3)]
    [InlineData(1001, 0)]
    public async Task should_only_prune_after_scanning_the_entire_directory(int entries, int deleted)
    {
        Directory.Names = Dumps.Select(file => file.Name)
            .Concat(Enumerable.Range(0, entries - Dumps.Length).Select(index => $"unrelated-{index}"));

        await Retention.Prune(Settings(), 2, Logger);

        Deleted().Count.ShouldEqual(deleted);
        Logged(LogLevel.Warning).ShouldEqual(entries > 1000);
    }
}
