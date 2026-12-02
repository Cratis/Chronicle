// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public class and_rechecking_an_entry_runs_out_of_time : given.a_dump_directory
{
    void Establish()
    {
        var reads = 0;
        Directory.Entries[Dumps[^1].Name] = () =>
        {
            if (++reads == 2)
            {
                Clock.AdvancePastBudget();
            }

            return Dumps[^1];
        };
    }

    Task Because() => Retention.Prune(Settings(), 2, Logger);

    [Fact] void should_not_begin_deleting() => Deleted().ShouldBeEmpty();
    [Fact] void should_warn() => Logged(LogLevel.Warning).ShouldBeTrue();
}
