// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public class and_a_directory_component_is_a_link : given.a_dump_directory
{
    public static bool IsLinux => OperatingSystem.IsLinux();

    [Theory(SkipUnless = nameof(IsLinux), Skip = "The no-follow filesystem adapter runs on Linux.")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_leave_the_target_alone_and_warn(bool linkIsTheLastComponent)
    {
        var root = System.IO.Directory.CreateTempSubdirectory();
        try
        {
            var real = root.CreateSubdirectory("real");
            var dumps = linkIsTheLastComponent ? real : real.CreateSubdirectory("dumps");
            var linked = root.FullName + "/linked";
            System.IO.Directory.CreateSymbolicLink(linked, real.FullName);
            var first = Path.Combine(dumps.FullName, "core.host.1");
            var second = Path.Combine(dumps.FullName, "core.host.2");
            await File.WriteAllTextAsync(first, "first dump");
            await File.WriteAllTextAsync(second, "second dump");
            var configuredDirectory = linkIsTheLastComponent ? linked : Path.Combine(linked, "dumps");

            await CrashDumpRetention.Apply(Settings(Path.Combine(configuredDirectory, "core.%h.%t")), 1, Logger);

            File.Exists(first).ShouldBeTrue();
            File.Exists(second).ShouldBeTrue();
            Logged(LogLevel.Warning).ShouldBeTrue();
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
