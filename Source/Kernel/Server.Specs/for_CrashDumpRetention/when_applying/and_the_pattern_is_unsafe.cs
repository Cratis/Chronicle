// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public class and_the_pattern_is_unsafe : given.a_dump_directory
{
    [Theory]
    [InlineData("/dumps/%t")]
    [InlineData("/dumps/%h%t%p")]
    [InlineData("/dumps/%x.bak")]
    [InlineData("/dumps/core.%t.%")]
    [InlineData("/dumps/%h/core.%t")]
    [InlineData("/dumps/link/../core.%t")]
    public async Task should_warn_without_accessing_the_directory(string pattern)
    {
        await Retention.Prune(Settings(pattern), 2, Logger);

        OpenedPaths.ShouldBeEmpty();
        Deleted().ShouldBeEmpty();
        Logged(LogLevel.Warning).ShouldBeTrue();
    }
}
