// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public class and_matching_dumps_outnumber_the_limit : given.a_dump_directory
{
    void Establish()
    {
        string[] foreign = ["core.pod.123.partial", "core.pod.123.PARTIAL", "core.pod.abc", "core.pod.Ⅳ", "core.pod.１２３", "core.pod.123\n", "core.pod!.123", "backup.123.bak", "core.pod.123.bak"];
        Directory.Names = Dumps.Select(file => file.Name).Reverse().Concat(foreign);
        foreach (var name in foreign)
        {
            Directory.Entries[name] = () => new CrashDumpFile(name, NewestWrite.AddMinutes(1), 100, 100);
        }
    }

    Task Because() => Retention.Prune(Settings(), 2, Logger);

    [Fact] void should_only_delete_the_three_oldest_matching_dumps_by_last_write_time() =>
        Deleted().ShouldEqual(Dumps.Skip(2).Reverse().Select(file => file.Name));

    [Fact] void should_report_the_retained_and_deleted_dumps() => Logged(LogLevel.Information).ShouldBeTrue();
}
