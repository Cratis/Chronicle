// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public class and_the_scan_encounters_an_io_failure : given.a_dump_directory
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_warn_and_continue_without_deleting_anything(bool missingDirectory)
    {
        if (missingDirectory)
        {
            OpenDirectory = _ => throw new DirectoryNotFoundException();
        }
        else
        {
            Directory.Entries[Dumps[^1].Name] = () => throw new UnauthorizedAccessException();
        }

        await Retention.Prune(Settings(), 2, Logger);

        Deleted().ShouldBeEmpty();
        Logged(LogLevel.Warning).ShouldBeTrue();
    }
}
