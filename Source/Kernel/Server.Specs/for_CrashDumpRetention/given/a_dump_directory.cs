// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.given;

public class a_dump_directory : Specification
{
    internal const string Pattern = "/dumps/core.%h.%t";

    internal static readonly DateTimeOffset NewestWrite = DateTimeOffset.UnixEpoch.AddYears(50);

    internal Func<string, ICrashDumpDirectory> OpenDirectory;
    internal List<string> OpenedPaths;
    internal dump_directory Directory;
    internal ILogger Logger;
    internal manual_retention_clock Clock;
    internal CrashDumpRetention Retention;
    internal CrashDumpFile[] Dumps;

    void Establish()
    {
        Logger = Substitute.For<ILogger>();
        Logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        Clock = new();
        Directory = new();
        OpenDirectory = _ => Directory;
        OpenedPaths = [];
        Retention = new(Open, Clock);
        Dumps = Enumerable.Range(1, 5).Select(index => new CrashDumpFile($"core.pod-1.node.{index}", NewestWrite.AddMinutes(1 - index), 100, (ulong)index)).ToArray();
        Directory.Names = Dumps.Select(file => file.Name);
        foreach (var dump in Dumps)
        {
            Directory.Entries[dump.Name] = () => dump;
        }
    }

    internal static CrashDumpSettings Settings(string? pattern = Pattern, string? enabled = "1") => CrashDumpSettings.Read(name => name switch
    {
        "DOTNET_DbgEnableMiniDump" => enabled,
        "DOTNET_DbgMiniDumpName" => pattern,
        "DOTNET_DbgMiniDumpType" => "2",
        _ => null
    });

    internal IReadOnlyList<string> Deleted() => Directory.DeletedNames;

    internal bool Logged(LogLevel level) => Logger.ReceivedCalls()
        .Any(call => call.GetMethodInfo().Name == nameof(ILogger.Log) && Equals(call.GetArguments()[0], level));

    ICrashDumpDirectory Open(string path)
    {
        OpenedPaths.Add(path);
        return OpenDirectory(path);
    }
}
