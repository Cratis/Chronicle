// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public class and_retention_is_not_enabled : given.a_dump_directory
{
    [Theory]
    [InlineData(0, "1", Pattern)]
    [InlineData(-1, "1", Pattern)]
    [InlineData(2, null, Pattern)]
    [InlineData(2, "0", Pattern)]
    [InlineData(2, "true", Pattern)]
    [InlineData(2, "1", null)]
    public async Task should_not_access_the_dump_directory(int retain, string? enabled, string? pattern)
    {
        await Retention.Prune(Settings(pattern, enabled), retain, Logger);

        OpenedPaths.ShouldBeEmpty();
        Deleted().ShouldBeEmpty();
    }
}
